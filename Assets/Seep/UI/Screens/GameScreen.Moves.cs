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
        private const float DragStart = 8;
        private const float DragLift = 22;
        private const float DragSize = 1.08f;
        private const float PileReach = 12;
        private const float LeastOverlap = 0.2f;
        private const float Magnet = 0.35f;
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
        private Vector2? _placedAt;
        private int _dragEndFrame = -9;
        private (string title, string text) _dragText;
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
            Cancel();
            MoveDraft draft = Start(view);
            if (draft != null) Use(draft, draft.Decided, draft.Options);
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
            if (!CanChoose) return;
            if (_draft == null) Refuse(T("tapHandFirst"));
            else if (_draft.With(card) is MoveDraft next) Use(next, next.Decided, next.Options);
            else RefuseLoose(card);
        }

        private void TapHouse(House house)
        {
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
                if (decided.Kind == MoveKind.Capture && CanTakeBack)
                {
                    _pending = decided;
                    RefreshCover();
                }
                else Play(decided);
                return;
            }
            _choices = options.OrderBy(m => m.Kind == MoveKind.Throw).ThenByDescending(m => m.Loose.Count).ToArray();
            App.Haptics.Tick();
            PlaceHand();
            ShowTargets();
            RefreshCover();
        }

        private void Play(Move move)
        {
            if (!CanChoose) return;
            MoveError error = _game.Play(move);
            if (error == MoveError.None) return;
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

        private void Press(CardView view, Vector2 at)
        {
            (_pressed, _pressAt, _grab) = (view, at, at - view.worldBound.center);
        }

        private void MoveCard(CardView view, PointerMoveEvent e)
        {
            if (_pressed != view) return;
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
            if (!view.HasPointerCapture(e.pointerId)) view.CapturePointer(e.pointerId);
            DragTo(Aim(e.position));
        }

        private void ReleaseCard(CardView view, PointerUpEvent e)
        {
            _pressed = null;
            if (_dragged != view) return;
            Drop(Aim(e.position));
            if (view.HasPointerCapture(e.pointerId)) view.ReleasePointer(e.pointerId);
        }

        /// <summary>The card stays under the finger where it was taken hold of, a little higher so that it can be seen.</summary>
        private Vector2 Aim(Vector2 finger) => finger - _grab - new Vector2(0, DragLift);

        /// <summary>Lifts a card out of the hand and lights up everything on the table that it can be used with.</summary>
        internal bool BeginDrag(CardView view)
        {
            if (!CanChoose) return false;
            ForgetNews();
            if (_draft?.Card != view.Card)
            {
                Forget();
                _draft = Start(view);
                if (_draft == null)
                {
                    PlaceHand();
                    return false;
                }
            }
            _choices = null;
            _dragged = view;
            view.AddToClassList("card-drag");
            view.BringToFront();
            _ghostText = Ui.Text(string.Empty, "ghost-text");
            _screen.Add(_ghostText);
            _dragText = (null, null);
            _table.AddToClassList("table-drop");
            _pile.EnableInClassList("pile-hint", _draft.Captures.Count > 0);
            App.Haptics.Tick();
            PlaceHand();
            ShowTargets();
            return true;
        }

        /// <param name="centre">Where the middle of the card is, in screen points.</param>
        internal void DragTo(Vector2 centre)
        {
            centre = Inside(App.Root.worldBound, centre);
            Target target = TargetAt(centre);
            PutAt(_dragged, Pulled(centre, target), DragSize);
            MoveDraft with = target.Draft;
            _marked = with?.Decided ?? (target.Kind == TargetKind.Felt ? _draft.OnFelt : target.Kind == TargetKind.Pile && _draft.Captures.Count == 1 ? _draft.Captures[0] : null);
            _pile.EnableInClassList("pile-target", target.Kind == TargetKind.Pile && _draft.Captures.Count > 0);
            int ways = target.Kind == TargetKind.Pile ? _draft.Captures.Count : with?.Options.Count ?? 0;
            (string, string) text;
            if (target.Kind == TargetKind.None) text = (T("backToHand"), string.Empty);
            else if (_marked != null) text = (Strings.Describe(_marked, _shown), T("letGo"));
            else if (target.Kind == TargetKind.Felt) text = (T("dropOnLit"), string.Empty);
            else if (ways == 0) text = (T("notPossible"), string.Empty);
            else text = (T("ways", ways), T("letGoChoose"));
            ShowTargets(with);
            _ghostText.style.display = target.Kind == TargetKind.None ? DisplayStyle.None : DisplayStyle.Flex;
            _ghostText.EnableInClassList("ghost-no", target.Kind != TargetKind.None && _marked == null && (ways == 0 || target.Kind == TargetKind.Felt));
            PlaceGhostText(centre);
            if (text == _dragText) return;
            _dragText = text;
            _ghostText.text = text.Item1;
            RefreshCover();
        }

        /// <summary>A card or house that can be used draws the dragged card towards it, so the player feels where it will land.</summary>
        private Vector2 Pulled(Vector2 centre, Target target)
        {
            if (target.Draft == null || Settings.ReduceMotion) return centre;
            if (target.Kind == TargetKind.Loose) return Vector2.Lerp(centre, _loose[target.Loose].worldBound.center + new Vector2(8, 12), Magnet);
            return target.Kind == TargetKind.House ? Vector2.Lerp(centre, _houses[target.House.Value].worldBound.center, Magnet) : centre;
        }

        /// <summary>The words float above the card and stay on the screen.</summary>
        private void PlaceGhostText(Vector2 centre)
        {
            Vector2 at = _screen.WorldToLocal(centre);
            float width = _ghostText.layout.width, room = _screen.layout.width;
            if (float.IsNaN(width)) width = 160;
            _ghostText.style.left = Mathf.Clamp(at.x - width / 2, 4, Mathf.Max(4, room - width - 4));
            _ghostText.style.top = Mathf.Max(2, at.y - HandLayout.CardHeight * _handLayout.Scale * DragSize / 2 - 36);
        }

        /// <summary>
        /// Letting go plays the move, on the table as well as on the own pile. If the card could mean more than one thing there, it
        /// stays where it was put until the player chooses, or puts it on another card too. Over the hand it goes back.
        /// </summary>
        internal void Drop(Vector2 centre)
        {
            CardView view = _dragged;
            centre = Inside(App.Root.worldBound, centre);
            Target target = TargetAt(centre);
            MoveDraft draft = _draft;
            EndDrag();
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
            _placedAt = target.Kind == TargetKind.Pile ? (Vector2?)null : Inside(_table.worldBound, centre);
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
            _table.RemoveFromClassList("table-drop");
            _pile.RemoveFromClassList("pile-hint");
            _pile.RemoveFromClassList("pile-target");
            _ghostText?.RemoveFromHierarchy();
            _ghostText = null;
            _dragged = null;
            _marked = null;
            _dragEndFrame = Time.frameCount;
        }

        private enum TargetKind { None, Felt, Pile, Loose, House }

        private readonly struct Target
        {
            public Target(TargetKind kind, MoveDraft draft = null, Card loose = default, House house = null) => (Kind, Draft, Loose, House) = (kind, draft, loose, house);

            public TargetKind Kind { get; }

            /// <summary>What is meant when the card is let go here; null over something it cannot be used with.</summary>
            public MoveDraft Draft { get; }

            public Card Loose { get; }
            public House House { get; }
        }

        /// <summary>What the card lies on most. Something it can be used with wins over a neighbour that it only touches a little more.</summary>
        private Target TargetAt(Vector2 centre)
        {
            Rect pile = _pile.worldBound, table = _table.worldBound;
            if (new Rect(pile.x - PileReach, pile.y - PileReach, pile.width + 2 * PileReach, pile.height + 2 * PileReach).Contains(centre)) return new Target(TargetKind.Pile, _draft.Captures.Count > 0 ? _draft : null);
            if (!table.Contains(centre)) return new Target(TargetKind.None);
            Vector2 size = new Vector2(HandLayout.CardWidth, HandLayout.CardHeight) * (_handLayout.Scale * DragSize);
            var card = new Rect(centre - size / 2, size);
            var best = new Target(TargetKind.Felt, _draft);
            float most = LeastOverlap;
            void Try(Rect place, Func<Target> make)
            {
                float width = Mathf.Min(card.xMax, place.xMax) - Mathf.Max(card.xMin, place.xMin), height = Mathf.Min(card.yMax, place.yMax) - Mathf.Max(card.yMin, place.yMin);
                if (width <= 0 || height <= 0) return;
                Target target = make();
                float share = width * height / Mathf.Min(place.width * place.height, card.width * card.height) * (target.Draft != null ? 1.6f : 1);
                if (share <= most) return;
                (best, most) = (target, share);
            }
            foreach (KeyValuePair<Card, CardView> item in _loose) Try(item.Value.worldBound, () => new Target(TargetKind.Loose, _draft.With(item.Key), item.Key));
            foreach (KeyValuePair<int, HouseView> item in _houses) Try(item.Value.worldBound, () => new Target(TargetKind.House, _draft.With(_shown.HouseOf(item.Key)), house: _shown.HouseOf(item.Key)));
            return best;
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

        /// <summary>Gold is what the move uses. While a card is chosen, mint is what it can be used with and everything else is dimmed.</summary>
        /// <param name="over">The draft with the card or house that the dragged card is over.</param>
        private void ShowTargets(MoveDraft over = null)
        {
            Move marked = _marked ?? _hint?.Move;
            MoveDraft picked = over ?? _draft;
            bool choosing = _draft != null && _pending == null && CanChoose;
            foreach (KeyValuePair<Card, CardView> item in _loose)
            {
                bool gold = marked != null ? marked.Loose.Contains(item.Key) : picked?.Loose.Contains(item.Key) == true, usable = _draft?.With(item.Key) != null;
                item.Value.EnableInClassList("card-target", gold);
                item.Value.EnableInClassList("card-hint", usable && !gold);
                item.Value.EnableInClassList("card-dim", _draft != null && !usable && !gold);
                Tag(item.Value, choosing && usable ? _draft.With(item.Key) : null);
            }
            foreach (KeyValuePair<int, HouseView> item in _houses)
            {
                bool gold = marked != null ? MoveDraft.Uses(marked, item.Key) : picked?.Houses.Contains(item.Key) == true, usable = _draft?.With(_shown.HouseOf(item.Key)) != null;
                item.Value.EnableInClassList("house-target", gold);
                item.Value.EnableInClassList("house-hint", usable && !gold);
                item.Value.EnableInClassList("card-dim", _draft != null && !usable && !gold);
                Tag(item.Value, choosing && usable ? _draft.With(_shown.HouseOf(item.Key)) : null);
            }
        }

        /// <summary>Every card and house that lights up also says what happens there, before the card is let go.</summary>
        private static void Tag(VisualElement view, MoveDraft there)
        {
            Label tag = view.Q<Label>(className: "target-tag");
            if (there == null)
            {
                tag?.RemoveFromHierarchy();
                return;
            }
            if (tag == null) view.Add(tag = Ui.Text(string.Empty, "target-tag"));
            tag.pickingMode = PickingMode.Ignore;
            string text = Strings.Short(there.Options);
            if (tag.text != text) tag.text = text;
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
            else if (_dragged != null) Text(_dragText.title ?? string.Empty, _dragText.text ?? string.Empty, "cover-drag");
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
        private string Instead() => Settings.Hints && _draft.Options.Count > 0 ? T("tryInstead", Strings.Describe(_draft.Options.OrderBy(m => m.Kind == MoveKind.Throw).First(), _shown)) : string.Empty;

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
