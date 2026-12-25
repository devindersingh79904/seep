using System;
using Seep.Core.Table;
using Seep.Core.Tutorial;
using UnityEngine.UIElements;

namespace Seep.UI.Screens
{
    /// <summary>The prepared deal on the normal table, with one instruction at a time above it.</summary>
    internal sealed class TutorialScreen : GameScreen
    {
        private readonly TutorialMatch _tutorial;
        private readonly VisualElement _panel = Ui.Box("panel lesson");
        private int _shown;

        public TutorialScreen(App app, TutorialMatch tutorial) : base(app, tutorial.Session) => _tutorial = tutorial;

        internal TutorialMatch Tutorial => _tutorial;

        protected override bool ShowsNextTurn => !_tutorial.IsFinished;

        protected override bool IsRealMatch => false;

        protected override VisualElement TopPanel()
        {
            ShowStep();
            return _panel;
        }

        protected override void BeforeTurn() => ShowStep();

        public override void Tick(float seconds)
        {
            base.Tick(seconds);
            if (_tutorial.IsFinished && !IsBusy) ShowStep();
        }

        protected override bool Prefers(Move move) => !_tutorial.IsFinished && _tutorial.Teaches(move);

        protected override bool Accepts(int bid, Move move)
        {
            if (_tutorial.IsFinished) return false;
            if (move == null ? _tutorial.Teaches(bid) : _tutorial.Teaches(move)) return true;
            App.Haptics.Tick();
            Toast(T("tutorialOther"));
            return false;
        }

        private void ShowStep()
        {
            int step = _tutorial.Step;
            if (_shown == step) return;
            _shown = step;
            _panel.Clear();
            bool last = _tutorial.IsFinished;
            _panel.Add(Ui.Box("row", Ui.Text(T("t" + step + "t"), "heading gold grow"), Ui.Text(step + " / " + TutorialMatch.StepCount, "caption"),
                Ui.Button(T(last ? "tutorialDone" : "skip"), last ? "btn-small btn-primary lesson-skip" : "btn-small btn-quiet lesson-skip", App.ShowHome)));
            _panel.Add(Ui.Text(T("t" + step + "b"), "body"));
        }
    }
}
