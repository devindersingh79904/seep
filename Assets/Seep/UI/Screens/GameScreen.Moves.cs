using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Seep.Core.Bots;
using Seep.Core.Cards;
using Seep.Core.Engine;
using Seep.Core.Online;
using Seep.Core.Session;
using Seep.Core.Table;
using UnityEngine;
using UnityEngine.UIElements;

namespace Seep.UI.Screens
{
    /// <summary>
    /// Playing a card, like at a real table: one tap or one drag, and it is done. Tapping and dragging build the same
    /// <see cref="MoveDraft"/>, so both always lead to the same move. The game asks only when a card can really be used in more than
    /// one way, and says why when it cannot be used at all. The questions and answers appear in the turn bar.
    /// </summary>
    internal partial class GameScreen
    {
        private const float HandLift = 8;
        private const float DragStart = 6;
        private const float DragLift = 22;
        private const float DragSize = 1.12f;

        /// <summary>A held card leans against the way it is pulled, like paper in the air.</summary>
        private const float LeanPerSpeed = 0.012f;
        private const float MostLean = 11;
        private const float Follow = 14;

        /// <summary>Let go while moving up faster than this, in dp a second, a card is thrown from the hand.</summary>
        private const float ThrowSpeed = 700;

        /// <summary>The finger moves this far until the card has risen above it, so it never jumps.</summary>
        private const float LiftWay = 60;
        private const float Reach = 14;

        /// <summary>Up to this many meanings are chosen by the place where the card is let go; more are listed afterwards.</summary>
        private const int MostPads = 3;
        private const float PadWidth = 124;
        private const float PadHeight = 46;
        private const float PadGap = 6;

        /// <summary>So close to the middle of the place nothing is chosen yet; let go there and the choice is asked for.</summary>
        private const float Undecided = 7;
        private const float PileReach = 12;
        private const float LeastOverlap = 0.12f;
        private const float LeastWrong = 0.45f;

        /// <summary>The cards of a house; below them stands only a name, and a card put there is meant for the felt.</summary>
        private const float CardsOfHouse = 0.7f;
        private const float UndoSeconds = 2.2f;
        private const double UndoNeedsSeconds = 5;
        private const float BiddingHeight = 60;
        private const float LowScreen = 740;
        private const float TightScreen = 620;
        private const long ReasonMs = 5200;
        private const long TipMs = 7000;

        private MoveDraft _draft;

        /// <summary>A pickup that is shown but can still be taken back. The game, and everybody online, hears of it only afterwards.</summary>
        private Move _pending;

        /// <summary>A pickup that was already shown while it could be taken back, so its event needs no animation.</summary>
        private Move _settled;
        private bool _undone;
        private bool _kept;
        private IReadOnlyList<Move> _choices;
        private Hint _hint;
        private string _reason;
        private string _tip;
        private Move _marked;
        private CardView _pressed;
        private CardView _dragged;
        private Vector2 _pressAt;
        private Vector2 _grab;
        private Vector2 _speed;
        private Vector2 _speedAt;
        private float _speedTime;
        private Vector2 _dragAt;
        private Vector2 _swingAt;
        private float _dragSize;
        private IVisualElementScheduledItem _swing;
        private Vector2? _placedAt;

        /// <summary>Played and on its way to the server. It stays where it was put until the answer is there.</summary>
        private Card? _sent;
        private int _dragEndFrame = -9;
        private readonly List<Target> _aims = new List<Target>();
        private Target _over;
        private VisualElement _pads;
        private IReadOnlyList<Move> _padMoves;
        private Move _leaning;
        private Label _ghostText;
        private VisualElement _bidding;
        private VisualElement _talk;
        private IVisualElementScheduledItem _reasonEnd;
        private double _talkUntil;
        private int _talkShown = -1;
        private int _ownTurns;

        private bool CanChoose => IsMyMove && _game.Phase == SessionPhase.HumanTurn && _pending == null && !Paused && !_lost && _game.State.IsPlaying;

        // ---- Bidding ----

        /// <summary>One tap on a value is the bid. Values without a card in hand cannot be tapped.</summary>
        private void ShowBidding()
        {
            HideBidding();
            ShowFaceDown();
            IReadOnlyList<int> legal = _game.State.LegalBids;
            _bidding = Ui.Box("bidding");
            for (int value = House.MinValue; value <= House.MaxValue; value++)
            {
                int number = value;
                Button bid = Ui.Button(Card.RankText(number), "bid", () => MakeBid(number));
                bid.name = "bid-" + number;
                bid.SetEnabled(legal.Contains(number));
                _bidding.Add(bid);
            }
            _table.Add(_bidding);
            PlaceBidding();
        }

        private void PlaceBidding()
        {
            if (_bidding == null) return;
            Rect area = Area;
            (_bidding.style.left, _bidding.style.top, _bidding.style.width, _bidding.style.height) = (Edge, area.yMax - BiddingHeight, _table.layout.width - 2 * Edge, BiddingHeight);
        }

        private void HideBidding()
        {
            _bidding?.RemoveFromHierarchy();
            _bidding = null;
        }

        private void MakeBid(int value)
        {
            if (_game.Phase != SessionPhase.HumanTurn || _game.State.Phase != MatchPhase.Bidding || _lost) return;
            if (!_game.State.LegalBids.Contains(value)) Refuse(T("whyBidNotAllowed"));
            else if (!Allows(value)) Refuse(T("tutorialOther"));
            else _game.MakeBid(value);
        }

        // ---- Tapping ----

        /// <summary>A card with one legal move is played at once.</summary>
        private void Tap(CardView view)
        {
            if (_game.Phase == SessionPhase.HumanTurn && _game.State.Phase == MatchPhase.Bidding && !Paused) MakeBid(view.Card.Value);
            if (!CanChoose) return;
            if (_draft?.Card == view.Card)
            {
                Cancel();
                return;
            }
            if (_draft != null) Cancel();
            else ForgetNews();
            MoveDraft draft = Start(view);
            if (draft == null) return;
            if (_stack.Count > 1)
            {
                // Table cards that were put together beforehand: the card is meant for all of them.
                MoveDraft all = WithAll(draft, _stack);
                if (all == null)
                {
                    RefuseStack(view);
                    return;
                }
                draft = all;
            }
            Use(draft, draft.Decided, draft.Options);
        }

        /// <summary>Null when the card cannot be played now; the reason is shown then.</summary>
        private MoveDraft Start(CardView view)
        {
            TurnContext turn = _game.State.Turn;
            MoveDraft draft = MoveDraft.Start(turn, view.Card, Allows);
            if (draft.Options.Count > 0) return draft;
            Shake(view);
            if (MoveRules.Legal(turn, view.Card).Count > 0) Refuse(T("tutorialOther"));
            else Explain(MoveRules.Validate(turn, Move.Throw(view.Card)), view.Card, view.Card.Value);
            return null;
        }

        private void TapLoose(Card card)
        {
            if (!CanChoose || Time.frameCount - _dragEndFrame <= 1) return;
            if (_draft == null && _stack.Any(s => s.Is(card))) Cancel();
            else if (_draft == null) Refuse(T("tapHandFirst"));
            else if (_draft.With(card) is MoveDraft next) Use(next, next.Decided, next.Options);
            else RefuseLoose(card);
        }

        private void TapHouse(House house)
        {
            if (Time.frameCount - _dragEndFrame <= 1) return;
            if (!CanChoose || _draft == null) ShowHouse(house);
            else if (_draft.With(house) is MoveDraft next) Use(next, next.Decided, next.Options);
            else RefuseHouse(house);
        }

        /// <summary>Plays the move when there is only one meaning. Otherwise the card waits and the player chooses.</summary>
        private void Use(MoveDraft draft, Move decided, IReadOnlyList<Move> options)
        {
            ForgetNews();
            _draft = draft;
            if (decided != null && !Settings.AskFirst)
            {
                PlayOrHold(decided);
                return;
            }
            _choices = InOrder(options);
            App.Haptics.Tick();
            PlaceHand();
            ShowTargets();
            RefreshCover();
        }

        private static IReadOnlyList<Move> InOrder(IReadOnlyList<Move> options) => options.OrderBy(m => m.Kind == MoveKind.Throw).ThenByDescending(m => m.Loose.Count).ToArray();

        /// <summary>A pickup can be taken back for a moment, everything else is played at once.</summary>
        private void PlayOrHold(Move move)
        {
            if (move.Kind == MoveKind.Capture && CanTakeBack)
            {
                _pending = move;
                RefreshCover();
            }
            else Play(move);
        }

        private void Play(Move move)
        {
            if (!CanChoose) return;
            MoveError error = _game.Play(move);
            if (error == MoveError.None)
            {
                _sent = move.Card;
                return;
            }
            Cancel();
            Explain(error, move.Card, move.Card.Value);
        }

        /// <summary>Not in a lesson, and not when the time for the turn is nearly over.</summary>
        private bool CanTakeBack => IsRealMatch && CanChoose && (_remote == null || _remote.Deadline - RemoteGame.Clock() > UndoNeedsSeconds);

        private float HoldSeconds => (Settings.Fast ? UndoSeconds * .7f : UndoSeconds) * App.WaitScale;

        /// <summary>
        /// Shows a pickup at once and plays it a moment later, so that a card put on the wrong place can be taken back. Most of that
        /// moment is the animation itself.
        /// </summary>
        private IEnumerator HoldPickup()
        {
            Move move = _pending;
            TurnContext turn = _game.State.Turn;
            float end = Time.realtimeSinceStartup + HoldSeconds;
            yield return AnimateCapture(_viewer, move, turn.Table.Apply(move, turn.Seat, turn.Partner));
            while (Time.realtimeSinceStartup < end && !_undone && !_kept && !_lost && _game.Phase == SessionPhase.HumanTurn) yield return null;
            bool back = _undone || _lost || _game.Phase != SessionPhase.HumanTurn;
            (_pending, _undone, _kept) = (null, false, false);
            Forget();
            if (back)
            {
                ShowTable(turn.Table);
                if (_game.Phase == SessionPhase.HumanTurn) ShowState();
            }
            else
            {
                _settled = move;
                MoveError error = _game.Play(move);
                if (error != MoveError.None)
                {
                    _settled = null;
                    ShowState();
                    Explain(error, move.Card, move.Card.Value);
                }
            }
            RefreshCover();
        }

        private void TakeBack()
        {
            if (_pending == null) return;
            App.Haptics.Tick();
            _undone = true;
        }

        /// <summary>The card goes back to the hand and nothing has happened.</summary>
        private void Cancel()
        {
            Forget();
            ForgetNews();
            Unstack();
            PlaceHand();
            ShowTargets();
            RefreshCover();
        }

        private void Forget() => (_draft, _choices, _placedAt, _marked) = (null, null, null, null);

        private void ForgetNews()
        {
            (_hint, _reason, _tip) = (null, null, null);
            _reasonEnd?.Pause();
        }

        // ---- Dragging ----

        /// <summary>The card holds the finger from the first touch. A quick flick may leave the card before the next frame, and would be lost.</summary>
        private void Press(CardView view, PointerDownEvent e)
        {
            Vector2 at = e.position;
            (_pressed, _pressAt, _grab) = (view, at, at - view.worldBound.center);
            (_speed, _speedAt, _speedTime) = (Vector2.zero, at, Time.realtimeSinceStartup);
            view.CapturePointer(e.pointerId);
        }

        private void Measure(Vector2 finger)
        {
            float now = Time.realtimeSinceStartup, passed = now - _speedTime;
            if (passed < 0.004f) return;
            _speed = Vector2.Lerp(_speed, (finger - _speedAt) / passed, Mathf.Clamp01(passed * 30));
            (_speedAt, _speedTime) = (finger, now);
        }

        private void MoveCard(CardView view, PointerMoveEvent e)
        {
            if (_pressed != view) return;
            Measure(e.position);
            if (_dragged == null)
            {
                if (((Vector2)e.position - _pressAt).sqrMagnitude < DragStart * DragStart) return;
                if (!BeginDrag(view))
                {
                    _pressed = null;
                    _dragEndFrame = Time.frameCount;
                    return;
                }
            }
            DragTo(Aim(e.position));
            e.StopPropagation();
        }

        private void ReleaseCard(CardView view, PointerUpEvent e)
        {
            _pressed = null;
            if (_dragged == view)
            {
                Measure(e.position);
                if (_speed.y < -ThrowSpeed && TargetAt(Aim(e.position)).Kind == TargetKind.None) ThrowDragged();
                else Drop(Aim(e.position));
            }
            if (view.HasPointerCapture(e.pointerId)) view.ReleasePointer(e.pointerId);
        }

        /// <summary>A flick out of the hand that ends before the table means the same as a tap, and the card flies on from here.</summary>
        internal void ThrowDragged()
        {
            CardView view = _dragged;
            Vector2 at = view.worldBound.center;
            bool clear = _draft.Decided != null && !Settings.AskFirst;
            EndDrag();
            Forget();
            if (clear) _placedAt = at;
            PlaceHand();
            Tap(view);
        }

        /// <summary>The card stays under the finger where it was taken hold of, a little higher so that it can be seen.</summary>
        private Vector2 Aim(Vector2 finger) => finger - _grab - new Vector2(0, DragLift * Mathf.Clamp01((finger - _pressAt).magnitude / LiftWay));

        /// <summary>Lifts a card out of the hand and lights up everything on the table that it can be used with.</summary>
        internal bool BeginDrag(CardView view)
        {
            if (!CanChoose) return false;
            ForgetNews();
            // A card that already lies on the table is taken up again: it may go somewhere else now.
            Forget();
            if (_stack.Count == 1) _stack.Clear();
            _draft = Start(view);
            if (_draft == null)
            {
                PlaceHand();
                return false;
            }
            _dragged = view;
            FindAims();
            _over = default;
            view.RemoveFromClassList("card-rest");
            view.AddToClassList("card-drag");
            view.Lifted = true;
            _dragAt = _swingAt = view.worldBound.center;
            _dragSize = 1;
            if (Settings.ReduceMotion) _dragSize = DragSize;
            else _swing = _screen.schedule.Execute(Swing).Every(1);
            view.BringToFront();
            _ghostText = Ui.Text(string.Empty, "ghost-text");
            _ghostText.style.display = DisplayStyle.None;
            _screen.Add(_ghostText);
            _pile.EnableInClassList("pile-hint", _draft.Captures.Count > 0);
            App.Haptics.Tick();
            PlaceHand();
            ShowTargets();
            RefreshCover();
            return true;
        }

        /// <summary>
        /// Everything the card could be put on, worked out once when it is lifted. While it moves only distances are compared, so it
        /// stays under the finger on a slow phone too.
        /// </summary>
        private void FindAims()
        {
            _aims.Clear();
            MoveDraft stacked = _stack.Count > 1 ? WithAll(_draft, _stack) : null;
            MoveDraft Meant(Piece piece, MoveDraft alone) => _stack.Count > 1 && _stack.Contains(piece) ? stacked : alone;
            foreach (KeyValuePair<Card, CardView> item in _loose) _aims.Add(new Target(TargetKind.Loose, Meant(new Piece(item.Key), _draft.With(item.Key)), item.Key, view: item.Value));
            foreach (KeyValuePair<int, HouseView> item in _houses)
            {
                House house = _shown.HouseOf(item.Key);
                _aims.Add(new Target(TargetKind.House, Meant(new Piece(house), _draft.With(house)), house: house, view: item.Value));
            }
        }

        /// <param name="centre">Where the middle of the card is, in screen points.</param>
        internal void DragTo(Vector2 centre)
        {
            centre = Inside(App.Root.worldBound, centre);
            _dragAt = centre;
            PutAt(_dragged, centre, _dragSize);
            Target target = OnPads(centre) ? _over : TargetAt(centre);
            if (!target.Same(_over))
            {
                _over = target;
                ShowOver(target);
            }
            if (_pads != null) Lean(centre);
            if (_ghostText.style.display == DisplayStyle.Flex) PlaceGhostText(centre);
        }

        /// <summary>The middle of the card stays with the finger. Only its angle and size follow softly.</summary>
        private void Swing(TimerState time)
        {
            if (_dragged == null || time.deltaTime <= 0) return;
            float seconds = time.deltaTime / 1000f, part = 1 - Mathf.Exp(-seconds * Follow);
            float lean = Mathf.Clamp((_dragAt.x - _swingAt.x) / seconds * LeanPerSpeed, -MostLean, MostLean);
            _swingAt = _dragAt;
            _dragged.Tilt = Mathf.Lerp(_dragged.Tilt, lean, part);
            if (Mathf.Abs(_dragged.Tilt) < 0.05f) _dragged.Tilt = 0;
            _dragSize = Mathf.Lerp(_dragSize, DragSize, part);
            PutAt(_dragged, _dragAt, _dragSize);
        }

        /// <summary>Only the place under the card says what will happen there. Everything else stays quiet.</summary>
        private void ShowOver(Target target)
        {
            bool pile = target.Kind == TargetKind.Pile;
            MoveDraft with = pile || target.Kind == TargetKind.Felt ? null : target.Draft;
            _marked = with?.Decided ?? (pile && _draft.Captures.Count == 1 ? _draft.Captures[0] : null);
            _pile.EnableInClassList("pile-target", pile && _draft.Captures.Count > 0);
            int ways = pile ? _draft.Captures.Count : with?.Options.Count ?? 0;
            _pads?.RemoveFromHierarchy();
            (_pads, _padMoves, _leaning) = (null, null, null);
            if (with != null && ways > 1 && ways <= MostPads)
            {
                ShowPads(target.View, InOrder(with.Options));
                ways = 0;
            }
            string text = _marked != null ? Strings.Describe(_marked, _shown) : ways > 1 ? T("letGoChoose") : string.Empty;
            _ghostText.text = text;
            _ghostText.style.display = text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (text.Length > 0 || _pads != null) App.Haptics.Tick();
            ShowTargets(with);
        }

        /// <summary>
        /// When the card could mean two things here, both stand side by side at the place, and the side it is let go on is the
        /// choice. So this takes no extra tap either.
        /// </summary>
        private void ShowPads(VisualElement place, IReadOnlyList<Move> moves)
        {
            _padMoves = moves;
            _pads = Ui.Box("drop-pads");
            _pads.pickingMode = PickingMode.Ignore;
            float room = _screen.layout.width, width = Mathf.Min(PadWidth, (room - 8) / moves.Count - PadGap), all = moves.Count * (width + PadGap);
            foreach (string text in Strings.DescribeAll(moves, _shown))
            {
                Label pad = Ui.Text(text, "drop-pad");
                (pad.style.width, pad.style.height, pad.style.marginLeft, pad.style.marginRight) = (width, PadHeight, PadGap / 2, PadGap / 2);
                _pads.Add(pad);
            }
            Rect at = _screen.WorldToLocal(place.worldBound);
            float above = at.yMin - PadHeight - PadGap;
            _pads.style.left = Mathf.Clamp(at.center.x - all / 2, 4, Mathf.Max(4, room - all - 4));
            _pads.style.top = above < 2 ? at.yMax + PadGap : above;
            _screen.Add(_pads);
        }

        /// <summary>The card may also be let go on one of the words themselves.</summary>
        private bool OnPads(Vector2 centre) => _pads != null && _pads.worldBound.Contains(centre);

        private void Lean(Vector2 centre)
        {
            Rect place = OnPads(centre) ? _pads.worldBound : _over.View.worldBound;
            float off = centre.x - place.center.x;
            int count = _padMoves.Count, i = Mathf.Clamp((int)((off / place.width + 0.5f) * count), 0, count - 1);
            Move move = count == 2 && Mathf.Abs(off) < Undecided ? null : _padMoves[i];
            if (move == _leaning) return;
            _leaning = _marked = move;
            for (int k = 0; k < count; k++) _pads[k].EnableInClassList("drop-pad-on", _padMoves[k] == move);
            if (move != null) App.Haptics.Tick();
            ShowTargets(_over.Draft);
        }

        /// <summary>The words float above the card and stay on the screen.</summary>
        private void PlaceGhostText(Vector2 centre)
        {
            Vector2 at = _screen.WorldToLocal(centre);
            float width = _ghostText.layout.width, room = _screen.layout.width;
            if (float.IsNaN(width)) width = 160;
            float x = Mathf.Clamp(at.x - width / 2, 4, Mathf.Max(4, room - width - 4));
            _ghostText.style.translate = new Translate(x, Mathf.Max(2, at.y - HandLayout.CardHeight * _handLayout.Scale * DragSize / 2 - 36));
        }

        /// <summary>
        /// Letting go plays the move, on the table as well as on the own pile. If the card could mean more than one thing there, it
        /// stays where it was put until the player chooses, or puts it on another card too. Over the hand it goes back.
        /// </summary>
        internal void Drop(Vector2 centre)
        {
            CardView view = _dragged;
            centre = Inside(App.Root.worldBound, centre);
            DragTo(centre);
            Target target = _over;
            Move leaning = _leaning;
            MoveDraft draft = _draft;
            EndDrag();
            if (leaning != null)
            {
                _placedAt = target.View.worldBound.center + RestOffset;
                PlaceHand();
                PlayOrHold(leaning);
                return;
            }
            switch (target.Kind)
            {
                case TargetKind.None:
                    Cancel();
                    return;
                case TargetKind.Pile when draft.Captures.Count == 0:
                    Cancel();
                    Shake(view);
                    Refuse(T("whyNothingToPick", Strings.Name(view.Card)));
                    return;
                case TargetKind.Loose when target.Draft == null:
                case TargetKind.House when target.Draft == null:
                    if (target.Kind == TargetKind.Loose) RefuseLoose(target.Loose);
                    else RefuseHouse(target.House);
                    return;
                case TargetKind.Felt when draft.OnFelt == null:
                    Cancel();
                    Refuse(T("dropOnLit") + ". " + (draft.Captures.Count > 0 && Strings.Has("whyMustPickUp") ? T("whyMustPickUp", Strings.Rank(view.Card.Value)) + "." : string.Empty));
                    return;
            }
            Move move = target.Kind == TargetKind.Pile ? (draft.Captures.Count == 1 ? draft.Captures[0] : null) : target.Kind == TargetKind.Felt ? draft.OnFelt : target.Draft.Decided;
            IReadOnlyList<Move> options = target.Kind == TargetKind.Pile ? draft.Captures : target.Kind == TargetKind.Felt && move != null ? new[] { move } : target.Draft.Options;
            // It lies on what it was put on, like a card on a real pile, until the move is clear.
            _placedAt = target.Kind == TargetKind.Pile ? (Vector2?)null : target.View != null && move == null ? target.View.worldBound.center + RestOffset : centre;
            if (target.View != null && move == null && _stack.Count == 0) _stack.Add(target.Piece);
            Use(target.Draft ?? draft, move, options);
        }

        /// <summary>The system took the touch away, for example for a phone call.</summary>
        private void ReturnDragged()
        {
            EndDrag();
            Cancel();
        }

        private void EndDrag()
        {
            _dragged.RemoveFromClassList("card-drag");
            _dragged.Lifted = false;
            _dragged.Tilt = 0;
            _swing?.Pause();
            _swing = null;
            _pile.RemoveFromClassList("pile-hint");
            _pile.RemoveFromClassList("pile-target");
            _ghostText?.RemoveFromHierarchy();
            _ghostText = null;
            _pads?.RemoveFromHierarchy();
            (_pads, _padMoves, _leaning) = (null, null, null);
            _dragged = null;
            _marked = null;
            _over = default;
            _aims.Clear();
            _dragEndFrame = Time.frameCount;
        }

        private enum TargetKind { None, Felt, Pile, Loose, House }

        private readonly struct Target
        {
            public Target(TargetKind kind, MoveDraft draft = null, Card loose = default, House house = null, VisualElement view = null) => (Kind, Draft, Loose, House, View) = (kind, draft, loose, house, view);

            /// <summary>The card or house on the table; null for the felt and the pile.</summary>
            public VisualElement View { get; }

            public Piece Piece => House != null ? new Piece(House) : new Piece(Loose);

            public bool Same(Target other) => Kind == other.Kind && View == other.View;

            public TargetKind Kind { get; }

            /// <summary>What is meant when the card is let go here; null over something it cannot be used with.</summary>
            public MoveDraft Draft { get; }

            public Card Loose { get; }
            public House House { get; }
        }

        /// <summary>
        /// What the card is meant for. Something it can be used with counts from a little further away, and wins over a neighbour that
        /// does not fit. A card that cannot be thrown goes to the nearest place that takes it, wherever on the table it is let go.
        /// </summary>
        private Target TargetAt(Vector2 centre)
        {
            Rect pile = _pile.worldBound;
            if (Grown(pile, PileReach).Contains(centre)) return new Target(TargetKind.Pile, _draft.Captures.Count > 0 ? _draft : null, view: _pile);
            if (!_table.worldBound.Contains(centre)) return new Target(TargetKind.None);
            Vector2 size = new Vector2(HandLayout.CardWidth, HandLayout.CardHeight) * (_handLayout.Scale * DragSize);
            var card = new Rect(centre - size / 2, size);
            Target best = default, wrong = default, nearest = default;
            float most = LeastOverlap, mostWrong = LeastWrong, near = float.MaxValue;
            foreach (Target aim in _aims)
            {
                Rect place = aim.View.worldBound;
                if (aim.Draft == null)
                {
                    if (aim.Kind == TargetKind.House) place.height *= CardsOfHouse;
                    float covered = Covered(card, place);
                    if (covered > mostWrong) (wrong, mostWrong) = (aim, covered);
                    continue;
                }
                float share = Covered(card, Grown(place, Reach)), distance = (place.center - centre).sqrMagnitude;
                if (share > most) (best, most) = (aim, share);
                if (distance < near) (nearest, near) = (aim, distance);
            }
            if (best.View != null) return best;
            if (wrong.View != null) return wrong;
            return _draft.OnFelt == null && nearest.View != null ? nearest : new Target(TargetKind.Felt, _draft);
        }

        private static Rect Grown(Rect r, float by) => new Rect(r.x - by, r.y - by, r.width + 2 * by, r.height + 2 * by);

        /// <summary>The share of the smaller one that both have in common.</summary>
        private static float Covered(Rect a, Rect b)
        {
            float width = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin), height = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
            return width <= 0 || height <= 0 ? 0 : width * height / Mathf.Min(a.width * a.height, b.width * b.height);
        }

        /// <summary>The nearest place where a whole card fits inside the area.</summary>
        private Vector2 Inside(Rect area, Vector2 middle)
        {
            Vector2 half = new Vector2(HandLayout.CardWidth, HandLayout.CardHeight) * (_handLayout.Scale * DragSize / 2);
            return new Vector2(Mathf.Clamp(middle.x, area.xMin + half.x, area.xMax - half.x), Mathf.Clamp(middle.y, area.yMin + half.y, area.yMax - half.y));
        }

        /// <summary>Shows a hand card with its middle at this place of the screen.</summary>
        private void PutAt(CardView view, Vector2 middle, float size = 1) => Put(view, _hand.WorldToLocal(middle), _handLayout.Scale * size);

        // ---- Marks ----

        private void Mark(Move move)
        {
            _marked = move;
            ShowTargets();
        }

        /// <summary>Gold is what the move uses. While a card is chosen, a thin mint edge shows what it can be used with.</summary>
        /// <param name="over">The draft with the card or house that the dragged card is over.</param>
        private void ShowTargets(MoveDraft over = null)
        {
            Move marked = _marked ?? _hint?.Move;
            MoveDraft picked = over ?? _draft;
            foreach (KeyValuePair<Card, CardView> item in _loose)
            {
                bool gold = marked != null ? marked.Loose.Contains(item.Key) : picked?.Loose.Contains(item.Key) == true;
                item.Value.EnableInClassList("card-target", gold);
                item.Value.EnableInClassList("card-hint", !gold && Fits(item.Value, () => _draft.With(item.Key)));
            }
            foreach (KeyValuePair<int, HouseView> item in _houses)
            {
                bool gold = marked != null ? MoveDraft.Uses(marked, item.Key) : picked?.Houses.Contains(item.Key) == true;
                item.Value.EnableInClassList("house-target", gold);
                item.Value.EnableInClassList("house-hint", !gold && Fits(item.Value, () => _draft.With(_shown.HouseOf(item.Key))));
            }
        }

        private bool Fits(VisualElement view, Func<MoveDraft> with)
        {
            if (_draft == null) return false;
            foreach (Target aim in _aims) if (aim.View == view) return aim.Draft != null;
            return with() != null;
        }

        // ---- The turn bar ----

        /// <summary>What lies over the turn bar: the lost connection, the dragged card, a reason, a choice, a hint or a tip.</summary>
        private void RefreshCover()
        {
            _cover.Clear();
            _cover.ClearClassList();
            _cover.AddToClassList("cover");
            void Text(string title, string text, string classes)
            {
                _cover.AddToClassList(classes);
                VisualElement box = Ui.Box("cover-text");
                if (title.Length > 0) box.Add(Ui.Text(title, "cover-title"));
                if (text.Length > 0) box.Add(Ui.Text(text, "cover-body"));
                _cover.Add(box);
            }
            Button Cross()
            {
                Button cross = Ui.IconButton(Glyph.Close, string.Empty, "btn-round", Cancel);
                cross.name = "cancel";
                return cross;
            }
            if (_lost) Text(T("connectingAgain"), T("seatSafe"), "cover-lost");
            else if (_pending != null)
            {
                Text(Strings.Describe(_pending, _game.State.Table), string.Empty, "cover-undo");
                Button undo = Ui.IconButton(Glyph.Refresh, T("undo"), "btn-small btn-secondary undo", TakeBack);
                undo.name = "undo";
                _cover.Add(undo);
                // A line that runs out with the time to take it back.
                VisualElement time = Ui.Box("undo-time");
                time.style.transitionDuration = new List<TimeValue> { new TimeValue(HoldSeconds) };
                time.schedule.Execute(() => time.AddToClassList("undo-out"));
                _cover.Add(time);
            }
            else if (_dragged != null) _cover.AddToClassList("hidden");
            else if (_reason != null) Text(string.Empty, _reason, "cover-reason");
            else if (_choices != null)
            {
                _cover.AddToClassList("cover-choice");
                IReadOnlyList<string> texts = Strings.DescribeAll(_choices, _shown);
                bool few = _choices.Count <= 2;
                VisualElement buttons = few ? Ui.Box("choices") : new ScrollView(ScrollViewMode.Horizontal) { horizontalScrollerVisibility = ScrollerVisibility.Hidden, verticalScrollerVisibility = ScrollerVisibility.Hidden }.With("choices");
                for (int i = 0; i < _choices.Count; i++)
                {
                    Move move = _choices[i];
                    Button choice = Ui.Button(texts[i], "choice" + (few ? string.Empty : " choice-fixed"), () => Play(move));
                    (choice.name, choice.userData) = ("choice", move);
                    buttons.Add(choice);
                }
                _cover.Add(Cross());
                _cover.Add(Ui.Box("choice-side", Ui.Text(T(_choices.Count > 1 ? "tip1" : "letGo").TrimEnd('.', '।'), "choice-help clip"), buttons));
                if (_choices.Count == 1) _cover.Q(className: "choice-help").style.display = DisplayStyle.None;
            }
            else if (_hint != null)
            {
                string what = _hint.Bid > 0 ? T("hintBid", RankName(_hint.Bid)) : _hint.Move.Kind == MoveKind.Throw ? Strings.Describe(_hint.Move, _shown) : T("hintMove", Strings.Name(_hint.Move.Card), Strings.Describe(_hint.Move, _shown));
                Text(what, _hint.Bid > 0 ? T("hintBidWhy") : T("hint" + _hint.Reason, _hint.Points), "cover-hint");
                Hint hint = _hint;
                Button play = Ui.Button(T("playIt"), "btn-small btn-primary", () =>
                {
                    if (hint.Bid > 0) MakeBid(hint.Bid);
                    else Play(hint.Move);
                });
                play.name = "play";
                _cover.Add(play);
                _cover.Add(Cross());
            }
            else if (_tip != null)
            {
                Text(T("yourTurn"), _tip, "cover-tip");
                // The tip lies over the light bulb of the turn bar, so it brings its own.
                Button bulb = Ui.IconButton(Glyph.Bulb, string.Empty, "btn-round", ShowHint);
                bulb.name = "hint-tip";
                if (Settings.Hints && IsRealMatch && !_game.IsPassAndPlay) _cover.Add(bulb);
                _cover.Add(Cross());
            }
            else _cover.AddToClassList("hidden");
        }

        /// <summary>A good move and the reason for it, worked out only from the own cards and the table.</summary>
        private void ShowHint()
        {
            if (_game.Phase != SessionPhase.HumanTurn || _pending != null || Paused || _lost) return;
            Cancel();
            _hint = Hint.For(_game.State);
            App.Haptics.Tick();
            PlaceHand();
            ShowTargets();
            RefreshCover();
        }

        /// <summary>Help for new players. Every tip is shown once; all of them are in "How to play".</summary>
        private void ShowTip()
        {
            _ownTurns++;
            if (!Settings.Hints || !IsRealMatch || _game.IsPassAndPlay) return;
            House mine = _game.State.Table.Houses.FirstOrDefault(h => h.IsOwnedBy(_viewer));
            string text = null;
            bool First(int number)
            {
                if ((Settings.TipsSeen & (1 << number)) != 0) return false;
                Settings.TipsSeen |= 1 << number;
                App.Save();
                return true;
            }
            if (First(0)) text = T("tip0");
            else if (mine != null && First(2)) text = T("tip2", Card.RankText(mine.Value));
            else if (_ownTurns >= 3 && First(3)) text = T("tip3");
            if (text == null) return;
            _tip = text;
            RefreshCover();
            // It leaves by itself: a tip never waits for a tap.
            _cover.schedule.Execute(() =>
            {
                if (_tip != text) return;
                _tip = null;
                RefreshCover();
            }).ExecuteLater(TipMs);
        }

        // ---- Refusing ----

        private void RefuseLoose(Card loose)
        {
            Card card = _draft.Card;
            (MoveError reason, int house) = _draft.WhyNot(loose);
            bool alone = !_draft.HasPicks;
            string instead = Instead();
            Shake(_loose[loose]);
            Cancel();
            int sum = card.Value + loose.Value;
            if (alone && reason == MoveError.NeedCard) Refuse(T("whyPairNeedCard", Strings.Name(card), Strings.Name(loose), Strings.Rank(house), house) + ". " + instead);
            else if (reason != MoveError.WrongTotal && reason != MoveError.None) Explain(reason, card, house == 0 ? card.Value : house, instead);
            else if (alone && card.Value != loose.Value && !House.IsValidValue(sum)) Refuse(T("whyPairNoHouse", Strings.Name(card), Strings.Name(loose), sum) + " " + instead);
            else Refuse(T("notTogether", Strings.Name(card), Strings.Name(loose)) + ". " + instead);
        }

        private void RefuseHouse(House house)
        {
            Card card = _draft.Card;
            MoveError reason = _draft.WhyNot(house).Reason;
            string instead = Instead();
            Shake(_houses[house.Value]);
            Cancel();
            Explain(reason, card, house.Value, instead);
        }

        /// <summary>What the chosen card can do instead.</summary>
        private string Instead() => Settings.Hints && _draft.Options.FirstOrDefault(m => m.Kind != MoveKind.Throw) is Move other ? T("tryInstead", Strings.Describe(other, _shown)) : string.Empty;

        /// <param name="value">The house the reason is about.</param>
        private void Explain(MoveError error, Card card, int value, string instead = "")
        {
            string why = Strings.Has("why" + error) ? T("why" + error, Strings.Rank(card.Value), Strings.Rank(error == MoveError.MustUseBid ? _game.State.Bid : value)) : T("whyOther");
            Refuse(instead.Length == 0 ? why : why.TrimEnd('.', '।') + (why.EndsWith("।", StringComparison.Ordinal) ? "। " : ". ") + instead);
        }

        /// <summary>Says in the turn bar why something cannot be done. It goes away by itself, or with the next touch.</summary>
        protected void Refuse(string why)
        {
            App.Haptics.Tick();
            _reason = why.Trim();
            ScreenReader.Say(_reason);
            RefreshCover();
            _reasonEnd?.Pause();
            _reasonEnd = _cover.schedule.Execute(() =>
            {
                _reason = null;
                RefreshCover();
            });
            _reasonEnd.ExecuteLater(ReasonMs);
        }

        private void Shake(VisualElement view)
        {
            if (Settings.ReduceMotion) return;
            float start = Time.realtimeSinceStartup;
            const float seconds = 0.36f;
            view.schedule.Execute(() =>
            {
                float t = (Time.realtimeSinceStartup - start) / seconds;
                view.style.rotate = t >= 1 ? new StyleRotate(StyleKeyword.Null) : new Rotate(Mathf.Sin(t * Mathf.PI * 6) * 5 * (1 - t));
            }).Every(16).Until(() => Time.realtimeSinceStartup - start > seconds + 0.05f);
        }

        // ---- Information ----

        private void ShowHouse(House house)
        {
            if (Paused) return;
            VisualElement sets = Ui.Box("house-sets");
            foreach (IReadOnlyList<Card> set in house.Sets)
            {
                VisualElement row = Ui.Box("row house-set");
                foreach (Card card in set) row.Add(new CardView(card, Settings.FourColourCards, "mini"));
                row.Add(Ui.Text("= " + Strings.Rank(house.Value), "label"));
                sets.Add(row);
            }
            Ui.Sheet(App.Root, T("houseTitle", Strings.Rank(house.Value)) + " = " + SumText.Of(house.Sets),
                Ui.Text(T(house.IsPakka ? "housePakka" : "houseNormal"), "body"),
                sets,
                Ui.Text(T("houseOwners", string.Join(", ", house.Owners.Select(o => _game.Seats[o].Name))), "body"),
                Ui.Text(T("housePoints", house.Points), "body"));
        }

        private void ShowPlayer(int seat)
        {
            if (Paused) return;
            string name = _game.Seats[seat].Name;
            RoomSeat player = _remote != null && !_remote.Players[seat].IsBot ? _remote.Players[seat] : null;
            string info = _game.Seats[seat].IsHuman ? T("cards", _counts[seat]) : T(_remote != null ? "botOnline" : "botInfo", T(_game.Seats[seat].Bot.ToString()));
            PlayerSheet.Show(App, name, player, info, seat, seat == _viewer || (_game.IsPassAndPlay && _game.Seats[seat].IsHuman), _muted, RefreshSeats);
        }

        // ---- Messages ----

        private void ToggleTalk()
        {
            if (_talk != null) CloseTalk();
            else if (!Paused && !_finished) OpenTalk();
        }

        /// <summary>
        /// All faces and messages at once, in a place of their own: the table gets smaller while they are open, and nothing is covered.
        /// </summary>
        private void OpenTalk()
        {
            Cancel();
            VisualElement faces = Ui.Box("talk-faces");
            foreach (TableTalk face in TalkMenu.Faces)
            {
                Button button = Ui.Button(string.Empty, "talk-face", () => Send(face));
                button.name = "say-" + face;
                button.Add(new Face(face, "face-still"));
                faces.Add(button);
            }
            faces.Add(Ui.Text(string.Empty, "talk-wait"));
            VisualElement grid = Ui.Box("talk-grid");
            foreach (TableTalk talk in TalkMenu.Messages)
            {
                Button button = Ui.Button(string.Empty, "talk-text", () => Send(talk));
                button.name = "say-" + talk;
                button.Add(Ui.Text(T("say" + talk), "talk-label"));
                if (talk == TableTalk.PartnerHelp && _seats.Length == 4) button.Add(new TeamMark(true));
                grid.Add(button);
            }
            bool low = !_wide && App.Root.layout.height < LowScreen;
            if (_wide || low)
            {
                grid[grid.childCount - 1].AddToClassList("talk-text-short");
                grid[grid.childCount - 2].AddToClassList("talk-text-mid");
                grid.Add(faces);
                _talk = Ui.Box("talk " + (_wide ? "talk-strip" : "talk-low"), grid);
            }
            else _talk = Ui.Box("talk", Ui.Box("talk-head", faces, Ui.IconButton(Glyph.Close, string.Empty, "btn-quiet", CloseTalk)), grid);
            PlaceTalk();
            _talkShown = -1;
            RefreshTalk();
        }

        /// <summary>Upright above the turn bar, sideways above the hand.</summary>
        private void PlaceTalk()
        {
            _screen.AddToClassList("talking");
            _screen.EnableInClassList("talking-low", !_wide && App.Root.layout.height < TightScreen);
            if (_wide) _screen.Insert(_screen.IndexOf(_hand), _talk);
            else _middle.Insert(_middle.IndexOf(_turnBar), _talk);
        }

        private void CloseTalk()
        {
            _talk?.RemoveFromHierarchy();
            _talk = null;
            _screen.RemoveFromClassList("talking");
            _screen.RemoveFromClassList("talking-low");
        }

        /// <summary>While the player has to wait, the messages cannot be tapped and the seconds count down. Playing cards goes on.</summary>
        private void RefreshTalk()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            int wait = Mathf.CeilToInt((float)Math.Max(_ownLimit.Wait(now), _talkUntil - now));
            if (wait <= 0) wait = 0;
            if (wait == _talkShown) return;
            _talkShown = wait;
            _talk.EnableInClassList("talk-waiting", wait > 0);
            _talk.Q<Label>(className: "talk-wait").text = T("talkWait", wait);
            _talk.Query<Button>(className: "talk-face").ForEach(b => b.SetEnabled(wait == 0));
            _talk.Query<Button>(className: "talk-text").ForEach(b => b.SetEnabled(wait == 0));
        }

        private void Send(TableTalk talk)
        {
            double now = Time.realtimeSinceStartupAsDouble;
            if (_talkUntil > now) return;
            if (!_ownLimit.Allow(talk, now))
            {
                if (_ownLimit.Wait(now) <= 0) CloseTalk();
                return;
            }
            CloseTalk();
            if (_remote == null) Hear(_viewer, talk);
            else App.Online.Say(talk, answer =>
            {
                if (answer.Flag("ok")) return;
                if (answer.Number("wait") > 0) _talkUntil = Time.realtimeSinceStartupAsDouble + answer.Number("wait");
                Refuse(answer.Number("wait") > 0 ? T("talkWait", answer.Number("wait")) : Strings.OnlineError(answer.Text("error")));
            });
        }

        private void OnSaid(int seat, TableTalk talk)
        {
            if (seat >= 0 && seat < _seats.Length && !_muted.Contains(seat)) Hear(seat, talk);
        }

        /// <summary>Shown beside the player who said it, in the language of the person who reads it.</summary>
        private void Hear(int seat, TableTalk talk)
        {
            string name = _game.Seats[seat].Name, text = T("say" + talk);
            ScreenReader.Say(T("says", name, text));
            if (TalkMenu.IsFace(talk)) _seats[seat].ShowFace(talk);
            else _seats[seat].Speak(text);
        }
    }
}
