using System.Collections.Generic;
using System.Linq;
using Seep.Core.Cards;
using Seep.Core.Profile;
using UnityEngine;
using UnityEngine.UIElements;

namespace Seep.UI.Screens
{
    /// <summary>The rules: for each one a small picture made of cards, and a few short points.</summary>
    internal sealed class RulesScreen : AppScreen
    {
        private const int Sections = 9;

        public RulesScreen(App app) : base(app) { }

        public override VisualElement Build() => Ui.Box("screen", Ui.Header(T("howToPlay"), OnBack), Ui.IconButton(Glyph.Star, T("startTutorial"), "btn-primary rule-learn", App.ShowTutorial), Content(App));

        /// <summary>First how a card is moved, then the rules. Shared with the in-game menu.</summary>
        public static VisualElement Content(App app)
        {
            bool four = app.Data.Settings.FourColourCards;
            return Ui.Scroll(Enumerable.Range(0, Sections + 1).Select(i =>
            {
                VisualElement picture = Ui.Box("rule-picture", Picture(i, four).Prepend(new Felt(app.Data.Settings.Theme, app.Data.Settings.Look == Look.Light)).ToArray());
                picture.pickingMode = PickingMode.Ignore;
                VisualElement points = Ui.Box("rule-points");
                foreach (string point in T("r" + i + "b").Split('\n')) points.Add(Ui.Box("rule-point", Ui.Box("rule-dot"), Ui.Text(point, "body rule-text")));
                return Ui.Box("panel", Ui.Text(T("r" + i + "t"), "heading gold"), picture, points);
            }).ToArray());
        }

        private static IEnumerable<VisualElement> Picture(int rule, bool four)
        {
            VisualElement One(string code, string classes = "")
            {
                Card.TryParse(code, out Card card);
                return new CardView(card, four, "mini rule-card " + classes);
            }
            VisualElement Sign(string text) => Ui.Text(text, "rule-sign");
            VisualElement Arrow() => new Icon(Glyph.Next, "icon rule-arrow");
            VisualElement Under(VisualElement what, string text) => Ui.Box("rule-under", what, Ui.Text(text, "rule-value"));
            VisualElement House(string value, bool pakka, params string[] codes)
            {
                VisualElement house = Ui.Box("rule-house");
                for (int i = 0; i < codes.Length; i++)
                {
                    VisualElement card = One(codes[i], i == 0 ? string.Empty : "rule-lapped");
                    card.style.rotate = new Rotate(-6 + 12f * i / (codes.Length - 1));
                    house.Add(card);
                }
                house.Add(Ui.Box("house-badge house-own rule-badge", Ui.Text(value, "house-value")));
                if (pakka) house.Add(Ui.Box("house-lock rule-lock", new Icon(Glyph.Lock, "house-lock-icon")));
                return house;
            }
            switch (rule)
            {
                case 0: return new[] { One("8H", "card-hint rule-moving"), Arrow(), One("8S", "card-target"), One("KD") };
                case 1: return new[] { Under(new Portrait(T("you"), 0, true), T("you")), Under(new Portrait(T("partner"), 3, true), T("partner")), Sign(":"), Under(new Portrait("P", 2, false), "Priya"), Under(new Portrait("K", 4, false), "Kavita") };
                case 2: return new[] { Under(One("KS"), "13"), Under(One("9S"), "9"), Under(One("10D"), "6"), Under(One("AH"), "1"), Under(One("QH"), "0") };
                case 3: return new[] { "9", "10", "J", "Q", "K" }.Select(v => Ui.Box("rule-bid" + (v == "J" ? " rule-bid-on" : string.Empty), Ui.Text(v, "rule-bid-text")));
                case 4: return new[] { One("8H"), Arrow(), One("8S"), One("5D"), Sign("+"), One("3C") };
                case 5: return new[] { One("4C"), Arrow(), One("KD"), One("10H"), One("4C", "card-target") };
                case 6: return new[] { One("6C"), Sign("+"), One("3D"), Sign("="), House("9", false, "6C", "3D") };
                case 7: return new[] { House("9", false, "6C", "3D"), Sign("+"), One("9H"), Sign("="), House("9", true, "6C", "3D", "9H") };
                case 8: return new[] { One("8H"), Arrow(), One("5D"), Sign("+"), One("3C"), Sign("="), Ui.Text("+50", "rule-large") };
                default: return new VisualElement[] { new Icon(Glyph.Trophy, "icon rule-trophy"), Ui.Text("+100", "rule-large") };
            }
        }
    }
}
