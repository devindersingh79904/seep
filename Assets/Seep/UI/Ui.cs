using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Seep.UI
{
    /// <summary>Small builders for the shared components in DESIGN.md.</summary>
    internal static class Ui
    {
        /// <summary>Called for every button press, for click sound and haptics.</summary>
        public static Action Pressed { get; set; }

        public static T With<T>(this T element, string classes, params VisualElement[] children) where T : VisualElement
        {
            foreach (string c in classes.Split(' ', StringSplitOptions.RemoveEmptyEntries)) element.AddToClassList(c);
            foreach (VisualElement child in children) element.Add(child);
            return element;
        }

        public static VisualElement Box(string classes, params VisualElement[] children) => new VisualElement().With(classes, children);

        public static Label Text(string text, string classes) => new Label(text) { pickingMode = PickingMode.Ignore }.With(classes);

        public static Button Button(string text, string classes, Action onClick) =>
            new Button(() =>
            {
                Pressed?.Invoke();
                onClick();
            }) { text = text }.With("btn " + classes);

        /// <summary>A button with a drawn icon in front of the text, or the icon alone when the text is empty.</summary>
        public static Button IconButton(Glyph glyph, string text, string classes, Action onClick)
        {
            Button button = Button(string.Empty, classes + (text.Length == 0 ? " btn-icon" : " btn-row"), onClick);
            button.Add(new Icon(glyph));
            if (text.Length > 0) button.Add(Text(text, "btn-text"));
            return button;
        }

        public static VisualElement Header(string title, Action onBack, VisualElement right = null) =>
            Box("header", IconButton(Glyph.Back, string.Empty, "btn-quiet", onBack), Text(title, "heading grow center clip"), right ?? Box("header-spacer"));

        /// <summary>A line that leads to another page.</summary>
        /// <param name="info">A second, quiet line, or null.</param>
        public static VisualElement Row(Glyph glyph, string name, string title, string info, string classes, Action onClick)
        {
            Button row = Button(string.Empty, "home-row " + classes, onClick);
            row.name = name;
            row.Add(new Icon(glyph));
            VisualElement text = Box("home-row-text", Text(title, "home-row-title"));
            if (info != null) text.Add(Text(info, "caption"));
            row.Add(text);
            row.Add(new Icon(Glyph.Next));
            return row;
        }

        /// <summary>A coin and an amount.</summary>
        public static VisualElement Coins(string amount, string classes = "coins") => Box(classes, new Icon(Glyph.Coin, "coin"), Text(amount, "coins-text"));

        public static VisualElement Pills<T>(IReadOnlyList<T> values, T selected, Func<T, string> label, Action<T> onSelect)
        {
            VisualElement row = Box("pills");
            foreach (T value in values)
            {
                Button pill = null;
                pill = Button(label(value), "pill", () =>
                {
                    foreach (VisualElement other in row.Children()) other.EnableInClassList("pill-on", other == pill);
                    onSelect(value);
                });
                pill.EnableInClassList("pill-on", EqualityComparer<T>.Default.Equals(value, selected));
                row.Add(pill);
            }
            return row;
        }

        public static VisualElement Switch(string label, bool value, Action<bool> onChange)
        {
            bool on = value;
            VisualElement track = Box("switch", Box("switch-knob"));
            track.EnableInClassList("switch-on", on);
            Button row = null;
            row = Button(string.Empty, "switch-row", () =>
            {
                on = !on;
                track.EnableInClassList("switch-on", on);
                onChange(on);
            });
            row.Add(Text(label, "body grow left"));
            track.pickingMode = PickingMode.Ignore;
            row.Add(track);
            return row;
        }

        public static ScrollView Scroll(params VisualElement[] children)
        {
            var view = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden, verticalScrollerVisibility = ScrollerVisibility.Hidden };
            view.AddToClassList("grow");
            foreach (VisualElement child in children) view.Add(child);
            // The view shrinks when the keyboard opens. Wait a frame so its scroll range is up to date.
            view.RegisterCallback<GeometryChangedEvent>(_ => view.schedule.Execute(() => ShowTypedField(view)));
            view.RegisterCallback<FocusInEvent>(_ => view.schedule.Execute(() => ShowTypedField(view)));
            return view;
        }

        /// <summary>A panel that slides over the bottom of <paramref name="host"/>. Back or a tap beside it closes it.</summary>
        public static VisualElement Sheet(VisualElement host, string title, params VisualElement[] content)
        {
            VisualElement overlay = Box("overlay overlay-bottom");
            overlay.name = "dialog";
            VisualElement panel = Box("panel sheet", Box("sheet-head", Text(title, "heading grow"), IconButton(Glyph.Close, string.Empty, "btn-quiet", overlay.RemoveFromHierarchy)));
            ScrollView body = Scroll(content);
            body.RemoveFromClassList("grow");
            body.AddToClassList("sheet-body");
            panel.Add(body);
            overlay.Add(panel);
            overlay.RegisterCallback<ClickEvent>(e => { if (e.target == overlay) overlay.RemoveFromHierarchy(); });
            host.Add(overlay);
            return overlay;
        }

        private static void ShowTypedField(ScrollView view)
        {
            if (!(view.focusController?.focusedElement is VisualElement focused)) return;
            TextField field = focused as TextField ?? focused.GetFirstAncestorOfType<TextField>();
            if (field != null && view.contentContainer.Contains(field)) view.ScrollTo(field);
        }

        /// <summary>A modal over <paramref name="host"/>. Returns it so callers can remove it.</summary>
        public static VisualElement Dialog(VisualElement host, string title, string body, string yes, string yesClass, Action onYes, string no = null, Action onNo = null)
        {
            VisualElement overlay = Box("overlay");
            overlay.name = "dialog";
            overlay.Add(Box("panel dialog", Text(title, "heading"), Text(body, "body gap"), Button(yes, yesClass, () => { overlay.RemoveFromHierarchy(); onYes(); })));
            if (no != null) overlay.Q(className: "dialog").Add(Button(no, "btn-secondary dialog-no", () => { overlay.RemoveFromHierarchy(); onNo?.Invoke(); }));
            host.Add(overlay);
            return overlay;
        }
    }
}
