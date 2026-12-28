using System;
using System.Collections.Generic;
using System.Linq;
using Seep.Core.Cards;
using Seep.Core.Session;
using Seep.Core.Table;
using UnityEngine;
using UnityEngine.UIElements;

namespace Seep.UI.Screens
{
    /// <summary>
    /// The cards and houses that lie on the table can be moved too, as at a real table: put a 4 on a 6, then a 10 from the hand on
    /// both. This only gathers what is meant; the game hears of it when a hand card is played with it.
    /// </summary>
    internal partial class GameScreen
    {
        private static readonly Vector2 RestOffset = new Vector2(10, 28);

        /// <summary>From one card of a stack to the next: downwards, so every rank can be read and the neighbours stay free.</summary>
        private static readonly Vector2 StackStep = new Vector2(4, 27);

        /// <summary>What was put together, the one that stayed in its place first.</summary>
        private readonly List<Piece> _stack = new List<Piece>();
        private VisualElement _heldPressed;
        private VisualElement _held;
        private Piece _heldPiece;
        private Vector2 _heldFrom;

        /// <summary>A loose card or a house on the table.</summary>
        private readonly struct Piece : IEquatable<Piece>
        {
            private readonly Card _card;

            public Piece(Card card) => (_card, House) = (card, null);

            public Piece(House house) => (_card, House) = (default, house);

            public House House { get; }

            public Card Card => _card;

            public bool Is(Card card) => House == null && _card == card;

            public bool Equals(Piece other) => House == null ? other.House == null && _card == other._card : other.House != null && House.Value == other.House.Value;

            public override bool Equals(object obj) => obj is Piece other && Equals(other);

            public override int GetHashCode() => House?.Value ?? 100 + _card.GetHashCode();
        }

        private VisualElement ViewOf(Piece piece) => piece.House != null ? _houses.TryGetValue(piece.House.Value, out HouseView house) ? house : null : _loose.TryGetValue(piece.Card, out CardView card) ? card : null;

        private static MoveDraft With(MoveDraft draft, Piece piece) => piece.House != null ? draft.With(piece.House) : draft.With(piece.Card);

        /// <summary>Null when the card cannot be used with all of them.</summary>
        private static MoveDraft WithAll(MoveDraft draft, IEnumerable<Piece> pieces)
        {
            foreach (Piece piece in pieces)
            {
                draft = With(draft, piece);
                if (draft == null) return null;
            }
            return draft;
        }

        private void MakeMovable(VisualElement view, Piece piece)
        {
            view.RegisterCallback<PointerDownEvent>(e =>
            {
                (_heldPressed, _heldFrom) = (view, e.position);
                view.CapturePointer(e.pointerId);
            });
            view.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (_heldPressed != view) return;
                if (_held == null)
                {
                    if (((Vector2)e.position - _heldFrom).sqrMagnitude < DragStart * DragStart) return;
                    if (!TakeUp(view, piece))
                    {
                        _heldPressed = null;
                        return;
                    }
                }
                MovePiece(e.position);
            });
            view.RegisterCallback<PointerUpEvent>(e =>
            {
                _heldPressed = null;
                if (_held == view) PutDown(e.position);
                if (view.HasPointerCapture(e.pointerId)) view.ReleasePointer(e.pointerId);
            });
            view.RegisterCallback<PointerCaptureOutEvent>(_ => { if (_held == view) PutBack(); });
        }

        private bool TakeUp(VisualElement view, Piece piece)
        {
            if (!CanChoose || _dragged != null) return false;
            ForgetNews();
            RefreshCover();
            (_held, _heldPiece) = (view, piece);
            _heldFrom -= (Vector2)view.worldBound.center;
            StopGliding(view);
            view.AddToClassList("held");
            if (view is CardView card) card.Lifted = true;
            view.BringToFront();
            App.Haptics.Tick();
            return true;
        }

        private void MovePiece(Vector2 finger)
        {
            Put(_held, _table.WorldToLocal(finger - _heldFrom), _tableScale * DragSize);
            (Piece? on, _) = UnderHeld(finger);
            foreach (VisualElement view in _loose.Values.Concat<VisualElement>(_houses.Values)) view.EnableInClassList("under", on.HasValue && ViewOf(on.Value) == view);
        }

        /// <summary>The piece below the held one, or the hand card that waits on the table.</summary>
        private (Piece? piece, bool waiting) UnderHeld(Vector2 finger)
        {
            var size = new Vector2(HandLayout.CardWidth, HandLayout.CardHeight) * _tableScale;
            var held = new Rect(finger - _heldFrom - size / 2, size);
            Piece? best = null;
            float most = LeastOverlap;
            foreach (Piece piece in _loose.Keys.Select(c => new Piece(c)).Concat(_shown.Houses.Select(h => new Piece(h))))
            {
                if (piece.Equals(_heldPiece)) continue;
                float share = Covered(held, Grown(ViewOf(piece).worldBound, Reach));
                if (share > most) (best, most) = (piece, share);
            }
            CardView waiting = _placedAt.HasValue && _draft != null ? _handViews.FirstOrDefault(v => v.Card == _draft.Card) : null;
            return (best, waiting != null && Covered(held, waiting.worldBound) > LeastOverlap);
        }

        /// <summary>One card or house of the table put on another, as a drag does it.</summary>
        internal bool PutOnTable(VisualElement view, Vector2 centre)
        {
            Piece piece = view is HouseView house ? new Piece(_shown.HouseOf(house.Value)) : new Piece(((CardView)view).Card);
            _heldFrom = view.worldBound.center;
            if (!TakeUp(view, piece)) return false;
            MovePiece(centre);
            PutDown(centre);
            return true;
        }

        private void PutDown(Vector2 finger)
        {
            Piece piece = _heldPiece;
            (Piece? on, bool waiting) = UnderHeld(finger);
            PutBack();
            if (_draft != null)
            {
                // A hand card already waits for more: this one belongs to it, too.
                if (!waiting && !(on.HasValue && _stack.Contains(on.Value))) return;
                MoveDraft next = With(_draft, piece);
                if (next == null)
                {
                    if (piece.House != null) RefuseHouse(piece.House);
                    else RefuseLoose(piece.Card);
                    return;
                }
                if (!_stack.Contains(piece)) _stack.Add(piece);
                PlaceStack();
                Use(next, next.Decided, next.Options);
                return;
            }
            if (!on.HasValue)
            {
                // Pulled out of the stack again.
                if (_stack.Contains(piece)) Unstack();
                return;
            }
            List<Piece> stack = _stack.Contains(on.Value) ? _stack.ToList() : new List<Piece> { on.Value };
            if (!stack.Contains(piece)) stack.Add(piece);
            if (!_game.State.Hand.Any(c => WithAll(MoveDraft.Start(_game.State.Turn, c, Allows), stack) != null))
            {
                Shake(ViewOf(piece));
                Refuse(T("noCardForBoth"));
                return;
            }
            Unstack();
            _stack.AddRange(stack);
            App.Haptics.Tick();
            App.Sounds.Play(Audio.Sound.Place);
            PlaceStack();
        }

        private void PutBack()
        {
            VisualElement view = _held;
            _held = null;
            _dragEndFrame = Time.frameCount;
            if (view == null) return;
            view.RemoveFromClassList("held");
            if (view is CardView card) card.Lifted = false;
            foreach (VisualElement other in _loose.Values.Concat<VisualElement>(_houses.Values)) other.RemoveFromClassList("under");
            Glide(view);
            PlacePieces();
        }

        private void Unstack()
        {
            if (_stack.Count == 0) return;
            _stack.Clear();
            PlacePieces();
        }

        /// <summary>Every card and house to its own place, and what was put together on one pile.</summary>
        private void PlacePieces()
        {
            foreach (KeyValuePair<VisualElement, Vector2> place in _corners)
            {
                if (place.Key == _held) continue;
                Glide(place.Key);
                Place(place.Key, place.Value, _tableScale);
            }
            PlaceStack();
        }

        private void PlaceStack()
        {
            if (_stack.Count < 2 || !(ViewOf(_stack[0]) is VisualElement first) || !_corners.TryGetValue(first, out Vector2 corner)) return;
            for (int i = 0; i < _stack.Count; i++)
            {
                VisualElement view = ViewOf(_stack[i]);
                if (view == null) continue;
                Glide(view);
                view.BringToFront();
                Place(view, corner + (i - (_stack.Count - 1) / 2f) * _tableScale * StackStep, _tableScale);
            }
        }

        private void RefuseStack(CardView view)
        {
            Shake(view);
            Cancel();
            Refuse(T("noCardForBoth"));
        }
    }
}
