using System;
using System.Collections.Generic;
using System.Linq;
using Seep.Core.Bots;
using Seep.Core.Online;
using Seep.Core.Profile;
using UnityEngine;
using UnityEngine.UIElements;

namespace Seep.UI
{
    /// <summary>The colours that code needs. The rest are in App.uss; both are listed in DESIGN.md.</summary>
    internal static class Palette
    {
        public static readonly Color Gold = new Color32(0xF5, 0xC4, 0x43, 255);
        public static readonly Color DarkGold = new Color32(0x9A, 0x6B, 0x16, 255);
        public static readonly Color Lavender = new Color32(0xCD, 0xBB, 0xFF, 255);
        public static readonly Color Text = new Color32(0xFF, 0xFD, 0xF8, 255);
        public static readonly Color Danger = new Color32(0xFF, 0x7A, 0x7A, 255);
        public static readonly Color Ink = new Color32(0x11, 0x18, 0x27, 255);

        public static (Color inner, Color outer) Felt(TableTheme theme) => theme switch
        {
            TableTheme.Green => (new Color32(0x1B, 0x7A, 0x4B, 255), new Color32(0x0A, 0x3F, 0x27, 255)),
            TableTheme.Midnight => (new Color32(0x3B, 0x3F, 0x8F, 255), new Color32(0x1A, 0x1C, 0x4A, 255)),
            TableTheme.Maroon => (new Color32(0x8E, 0x2B, 0x3E, 255), new Color32(0x4A, 0x12, 0x20, 255)),
            TableTheme.Royal => (new Color32(0x6A, 0x3A, 0x9E, 255), new Color32(0x33, 0x1A, 0x54, 255)),
            _ => (new Color32(0x0F, 0x58, 0x66, 255), new Color32(0x0A, 0x3E, 0x49, 255)),
        };

        public static Color Back(CardBackStyle style) => style switch
        {
            CardBackStyle.Navy => new Color32(0x1D, 0x2F, 0x6F, 255),
            CardBackStyle.Emerald => new Color32(0x0F, 0x5B, 0x45, 255),
            _ => new Color32(0x7A, 0x1B, 0x36, 255),
        };

        /// <summary>The table of the light look is always dark green, so that cards and golden marks stay easy to see.</summary>
        public static (Color inner, Color outer) LightFelt => (new Color32(0x25, 0x53, 0x44, 255), new Color32(0x1A, 0x3D, 0x32, 255));

        public static (Color top, Color bottom) Page(TableTheme theme) => theme switch
        {
            TableTheme.Green => (new Color32(0x0E, 0x33, 0x22, 255), new Color32(0x05, 0x19, 0x10, 255)),
            TableTheme.Midnight => (new Color32(0x1A, 0x1B, 0x3F, 255), new Color32(0x0A, 0x0B, 0x1D, 255)),
            TableTheme.Maroon => (new Color32(0x3A, 0x14, 0x1E, 255), new Color32(0x17, 0x08, 0x0D, 255)),
            TableTheme.Royal => (new Color32(0x2A, 0x17, 0x47, 255), new Color32(0x10, 0x09, 0x1F, 255)),
            _ => (new Color32(0x06, 0x2A, 0x32, 255), new Color32(0x05, 0x20, 0x27, 255)),
        };
    }

    /// <summary>Small colour gradients, made once and shared.</summary>
    internal static class Gradients
    {
        private const int Size = 64;

        private static readonly Dictionary<(Color, Color, bool), Texture2D> Made = new Dictionary<(Color, Color, bool), Texture2D>();

        public static Texture2D Vertical(Color top, Color bottom) => Get(top, bottom, false);

        public static Texture2D Radial(Color inner, Color outer) => Get(inner, outer, true);

        private static Texture2D Get(Color a, Color b, bool radial)
        {
            if (Made.TryGetValue((a, b, radial), out Texture2D made) && made != null) return made;
            int width = radial ? Size : 1;
            var texture = new Texture2D(width, Size, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float t = radial ? new Vector2(2f * x / (Size - 1) - 1, 2f * y / (Size - 1) - 1).magnitude / 1.3f : 1 - y / (Size - 1f);
                    texture.SetPixel(x, y, Color.Lerp(a, b, Mathf.SmoothStep(0, 1, t)));
                }
            }
            texture.Apply(false, true);
            Made[(a, b, radial)] = texture;
            return texture;
        }
    }

    internal enum Glyph { Menu, Back, Close, Coin, Lock, Share, Trophy, Flag, Book, Chart, Gear, People, Globe, Phone, Robot, Gift, Sort, Talk, Check, Plus, Clock, Star, Shield, Copy, Bulb, Mute, Block, Play, Next, Sound, Refresh, Edit }

    /// <summary>A drawn icon in the text colour, so that no icon font or picture is needed.</summary>
    internal sealed class Icon : VisualElement
    {
        private readonly Glyph _glyph;
        private readonly Color? _color;

        public Icon(Glyph glyph, string classes = "icon", Color? color = null)
        {
            _glyph = glyph;
            _color = color;
            pickingMode = PickingMode.Ignore;
            this.With(classes);
            generateVisualContent += Draw;
        }

        private void Draw(MeshGenerationContext context)
        {
            Rect r = contentRect;
            float size = Mathf.Min(r.width, r.height);
            if (size <= 0) return;
            Color color = _color ?? resolvedStyle.color;
            Painter2D p = context.painter2D;
            p.strokeColor = p.fillColor = color;
            p.lineWidth = size * .09f;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            Vector2 P(float x, float y) => new Vector2(r.center.x + (x - .5f) * size, r.center.y + (y - .5f) * size);
            void Line(params float[] xy)
            {
                p.BeginPath();
                p.MoveTo(P(xy[0], xy[1]));
                for (int i = 2; i < xy.Length; i += 2) p.LineTo(P(xy[i], xy[i + 1]));
                p.Stroke();
            }
            void Shape(params float[] xy)
            {
                p.BeginPath();
                p.MoveTo(P(xy[0], xy[1]));
                for (int i = 2; i < xy.Length; i += 2) p.LineTo(P(xy[i], xy[i + 1]));
                p.ClosePath();
                p.Stroke();
            }
            void Arc(float x, float y, float radius, float from = 0, float to = 360)
            {
                p.BeginPath();
                p.Arc(P(x, y), radius * size, from, to);
                p.Stroke();
            }
            void Dot(float x, float y, float radius)
            {
                p.BeginPath();
                p.Arc(P(x, y), radius * size, 0, 360);
                p.Fill();
            }
            switch (_glyph)
            {
                case Glyph.Menu:
                    Line(.15f, .27f, .85f, .27f);
                    Line(.15f, .5f, .85f, .5f);
                    Line(.15f, .73f, .85f, .73f);
                    break;
                case Glyph.Back: Line(.62f, .2f, .32f, .5f, .62f, .8f); break;
                case Glyph.Close:
                    Line(.22f, .22f, .78f, .78f);
                    Line(.78f, .22f, .22f, .78f);
                    break;
                case Glyph.Coin:
                    p.fillColor = Palette.Gold;
                    Dot(.5f, .5f, .46f);
                    p.strokeColor = Palette.DarkGold;
                    Arc(.5f, .5f, .33f);
                    p.fillColor = Palette.DarkGold;
                    p.BeginPath();
                    p.MoveTo(P(.5f, .3f));
                    p.LineTo(P(.65f, .5f));
                    p.LineTo(P(.5f, .7f));
                    p.LineTo(P(.35f, .5f));
                    p.ClosePath();
                    p.Fill();
                    break;
                case Glyph.Lock:
                    Shape(.22f, .46f, .78f, .46f, .78f, .86f, .22f, .86f);
                    Arc(.5f, .42f, .19f, 180, 360);
                    break;
                case Glyph.Share:
                    Line(.72f, .22f, .28f, .5f, .72f, .78f);
                    Dot(.72f, .22f, .13f);
                    Dot(.28f, .5f, .13f);
                    Dot(.72f, .78f, .13f);
                    break;
                case Glyph.Trophy:
                    Line(.28f, .15f, .72f, .15f);
                    Line(.28f, .15f, .3f, .42f, .5f, .58f, .7f, .42f, .72f, .15f);
                    Line(.28f, .22f, .12f, .24f, .18f, .42f, .31f, .45f);
                    Line(.72f, .22f, .88f, .24f, .82f, .42f, .69f, .45f);
                    Line(.5f, .58f, .5f, .78f);
                    Line(.3f, .85f, .7f, .85f);
                    break;
                case Glyph.Flag:
                    Line(.25f, .9f, .25f, .12f);
                    Shape(.25f, .14f, .8f, .3f, .25f, .52f);
                    break;
                case Glyph.Book:
                    Line(.5f, .25f, .5f, .84f);
                    Shape(.5f, .25f, .12f, .17f, .12f, .74f, .5f, .84f);
                    Shape(.5f, .25f, .88f, .17f, .88f, .74f, .5f, .84f);
                    break;
                case Glyph.Chart:
                    Shape(.12f, .55f, .34f, .55f, .34f, .86f, .12f, .86f);
                    Shape(.39f, .16f, .61f, .16f, .61f, .86f, .39f, .86f);
                    Shape(.66f, .4f, .88f, .4f, .88f, .86f, .66f, .86f);
                    break;
                case Glyph.Gear:
                    Arc(.5f, .5f, .25f);
                    Dot(.5f, .5f, .09f);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * Mathf.PI / 4;
                        Line(.5f + .3f * Mathf.Cos(a), .5f + .3f * Mathf.Sin(a), .5f + .4f * Mathf.Cos(a), .5f + .4f * Mathf.Sin(a));
                    }
                    break;
                case Glyph.People:
                    Dot(.35f, .33f, .15f);
                    Dot(.68f, .37f, .12f);
                    Arc(.35f, .84f, .25f, 180, 360);
                    Arc(.7f, .82f, .18f, 235, 360);
                    break;
                case Glyph.Globe:
                    Arc(.5f, .5f, .39f);
                    Line(.11f, .5f, .89f, .5f);
                    p.BeginPath();
                    p.MoveTo(P(.5f, .11f));
                    p.BezierCurveTo(P(.25f, .35f), P(.25f, .65f), P(.5f, .89f));
                    p.BezierCurveTo(P(.75f, .65f), P(.75f, .35f), P(.5f, .11f));
                    p.Stroke();
                    break;
                case Glyph.Phone:
                    Shape(.27f, .1f, .73f, .1f, .73f, .9f, .27f, .9f);
                    Line(.44f, .78f, .56f, .78f);
                    break;
                case Glyph.Robot:
                    Shape(.18f, .32f, .82f, .32f, .82f, .82f, .18f, .82f);
                    Line(.5f, .32f, .5f, .14f);
                    Dot(.36f, .53f, .07f);
                    Dot(.64f, .53f, .07f);
                    Line(.37f, .69f, .63f, .69f);
                    break;
                case Glyph.Gift:
                    Shape(.12f, .34f, .88f, .34f, .88f, .52f, .12f, .52f);
                    Line(.2f, .52f, .2f, .88f, .8f, .88f, .8f, .52f);
                    Line(.5f, .34f, .5f, .88f);
                    Line(.5f, .34f, .28f, .12f, .24f, .3f, .5f, .34f, .72f, .12f, .76f, .3f, .5f, .34f);
                    break;
                case Glyph.Sort:
                    Line(.3f, .15f, .3f, .85f);
                    Line(.12f, .67f, .3f, .85f, .48f, .67f);
                    Line(.7f, .85f, .7f, .15f);
                    Line(.52f, .33f, .7f, .15f, .88f, .33f);
                    break;
                case Glyph.Talk:
                    Shape(.1f, .16f, .9f, .16f, .9f, .68f, .48f, .68f, .28f, .88f, .28f, .68f, .1f, .68f);
                    Dot(.32f, .42f, .055f);
                    Dot(.5f, .42f, .055f);
                    Dot(.68f, .42f, .055f);
                    break;
                case Glyph.Check: Line(.16f, .54f, .4f, .77f, .85f, .26f); break;
                case Glyph.Plus:
                    Line(.5f, .18f, .5f, .82f);
                    Line(.18f, .5f, .82f, .5f);
                    break;
                case Glyph.Clock:
                    Arc(.5f, .5f, .38f);
                    Line(.5f, .28f, .5f, .5f, .66f, .6f);
                    break;
                case Glyph.Star:
                    p.BeginPath();
                    for (int i = 0; i < 10; i++)
                    {
                        float a = -Mathf.PI / 2 + i * Mathf.PI / 5, d = i % 2 == 0 ? .44f : .19f;
                        if (i == 0) p.MoveTo(P(.5f + d * Mathf.Cos(a), .5f + d * Mathf.Sin(a)));
                        else p.LineTo(P(.5f + d * Mathf.Cos(a), .5f + d * Mathf.Sin(a)));
                    }
                    p.ClosePath();
                    p.Fill();
                    break;
                case Glyph.Shield:
                    Shape(.5f, .1f, .84f, .22f, .8f, .6f, .5f, .9f, .2f, .6f, .16f, .22f);
                    Line(.34f, .48f, .47f, .61f, .67f, .37f);
                    break;
                case Glyph.Bulb:
                    Arc(.5f, .4f, .28f, 125, 415);
                    Line(.34f, .63f, .38f, .74f, .62f, .74f, .66f, .63f);
                    Line(.42f, .87f, .58f, .87f);
                    break;
                case Glyph.Sound:
                    Shape(.12f, .38f, .28f, .38f, .5f, .18f, .5f, .82f, .28f, .62f, .12f, .62f);
                    Arc(.52f, .5f, .17f, -50, 50);
                    Arc(.52f, .5f, .33f, -50, 50);
                    break;
                case Glyph.Mute:
                    Shape(.12f, .38f, .28f, .38f, .5f, .18f, .5f, .82f, .28f, .62f, .12f, .62f);
                    Line(.64f, .38f, .88f, .62f);
                    Line(.88f, .38f, .64f, .62f);
                    break;
                case Glyph.Block:
                    Arc(.5f, .5f, .38f);
                    Line(.24f, .24f, .76f, .76f);
                    break;
                case Glyph.Play: Shape(.28f, .16f, .8f, .5f, .28f, .84f); break;
                case Glyph.Next: Line(.38f, .2f, .68f, .5f, .38f, .8f); break;
                case Glyph.Refresh:
                    Arc(.5f, .5f, .34f, -30, 260);
                    Line(.82f, .12f, .82f, .34f, .6f, .34f);
                    break;
                case Glyph.Edit:
                    Shape(.14f, .86f, .2f, .62f, .66f, .16f, .84f, .34f, .38f, .8f);
                    Line(.55f, .28f, .72f, .45f);
                    break;
                case Glyph.Copy:
                    Shape(.34f, .1f, .86f, .1f, .86f, .64f, .34f, .64f);
                    Line(.34f, .34f, .14f, .34f, .14f, .9f, .66f, .9f, .66f, .64f);
                    break;
            }
        }
    }

    /// <summary>The team mark: a filled circle for the viewer's team and a diamond for the other, so colour is never the only sign.</summary>
    internal sealed class TeamMark : VisualElement
    {
        private readonly bool _own;

        public TeamMark(bool own)
        {
            _own = own;
            pickingMode = PickingMode.Ignore;
            AddToClassList("mark");
            generateVisualContent += Draw;
        }

        private void Draw(MeshGenerationContext context)
        {
            Vector2 c = contentRect.center;
            float r = Mathf.Min(contentRect.width, contentRect.height) / 2;
            Painter2D p = context.painter2D;
            p.fillColor = _own ? Palette.Gold : Palette.Lavender;
            p.BeginPath();
            if (_own) p.Arc(c, r, 0, 360);
            else
            {
                p.MoveTo(c + new Vector2(0, -r));
                p.LineTo(c + new Vector2(r, 0));
                p.LineTo(c + new Vector2(0, r));
                p.LineTo(c + new Vector2(-r, 0));
                p.ClosePath();
            }
            p.Fill();
        }
    }

    /// <summary>A player's round picture with the team colour around it. On their turn it glows, and online the ring runs out with the time.</summary>
    internal sealed class Portrait : VisualElement
    {
        private readonly Color _team;
        private bool _turn;
        private float _left = 1;

        public Portrait(string name, int colour, bool ownTeam)
        {
            _team = ownTeam ? Palette.Gold : Palette.Lavender;
            pickingMode = PickingMode.Ignore;
            AddToClassList("portrait");
            generateVisualContent += Draw;
            Color main = App.AvatarColour(colour);
            VisualElement face = Ui.Box("portrait-face", Ui.Text(System.Globalization.StringInfo.GetNextTextElement(name).ToUpperInvariant(), "portrait-text"));
            face.pickingMode = PickingMode.Ignore;
            face.style.backgroundImage = Gradients.Vertical(Color.Lerp(main, Color.white, .25f), Color.Lerp(main, Color.black, .3f));
            Add(face);
            Add(new TeamMark(ownTeam));
        }

        /// <param name="left">The share of the turn time that is left, from 1 to 0.</param>
        public void Show(bool turn, float left = 1)
        {
            if (_turn == turn && Mathf.Abs(_left - left) < .004f) return;
            (_turn, _left) = (turn, left);
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            Vector2 c = contentRect.center;
            float r = contentRect.width / 2;
            Painter2D p = context.painter2D;
            void Ring(float radius, float width, Color color, float share)
            {
                if (share <= 0) return;
                p.strokeColor = color;
                p.lineWidth = width;
                p.BeginPath();
                p.Arc(c, radius, -90, -90 + 360 * share);
                p.Stroke();
            }
            if (_turn) Ring(r - 1, 8, new Color(1, 1, 1, .22f), 1);
            Ring(r - 4, 3, _turn ? new Color(0, 0, 0, .5f) : _team, 1);
            if (_turn) Ring(r - 4, 5, _left < .34f ? Palette.Danger : Palette.Text, _left);
        }
    }

    /// <summary>A turning ring while something is loading.</summary>
    internal sealed class Spinner : VisualElement
    {
        private const float TurnsPerSecond = 0.9f;

        public Spinner(bool moves)
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("spinner");
            generateVisualContent += Draw;
            if (moves) schedule.Execute(MarkDirtyRepaint).Every(33);
        }

        private void Draw(MeshGenerationContext context)
        {
            float start = Time.realtimeSinceStartup * TurnsPerSecond % 1 * 360;
            Painter2D p = context.painter2D;
            p.strokeColor = Palette.Gold;
            p.lineWidth = 3;
            p.lineCap = LineCap.Round;
            p.BeginPath();
            p.Arc(contentRect.center, contentRect.width / 2 - 2, start, start + 260);
            p.Stroke();
        }
    }

    /// <summary>The card table: felt that is lighter in the middle, a golden rim and a faint woven pattern.</summary>
    internal sealed class Felt : VisualElement
    {
        private const float Tile = 34;

        public Felt(TableTheme theme, bool light = false)
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("felt");
            (Color inner, Color outer) = light ? Palette.LightFelt : Palette.Felt(theme);
            style.backgroundImage = Gradients.Radial(inner, outer);
            generateVisualContent += Draw;
        }

        private void Draw(MeshGenerationContext context)
        {
            Rect r = contentRect;
            Painter2D p = context.painter2D;
            // A thin golden inlay where the wooden rail meets the cloth.
            const float inset = 3, corner = 16;
            float right = r.xMax - inset, bottom = r.yMax - inset, left = r.xMin + inset, top = r.yMin + inset;
            p.strokeColor = new Color32(0xF5, 0xC4, 0x43, 120);
            p.lineWidth = 1.2f;
            p.BeginPath();
            p.MoveTo(new Vector2(left + corner, top));
            p.ArcTo(new Vector2(right, top), new Vector2(right, bottom), corner);
            p.ArcTo(new Vector2(right, bottom), new Vector2(left, bottom), corner);
            p.ArcTo(new Vector2(left, bottom), new Vector2(left, top), corner);
            p.ArcTo(new Vector2(left, top), new Vector2(right, top), corner);
            p.ClosePath();
            p.Stroke();
            p.strokeColor = new Color(1, 1, 1, .035f);
            p.lineWidth = 1;
            p.BeginPath();
            for (float x = Tile / 2; x < r.width; x += Tile)
            {
                for (float y = Tile / 2; y < r.height; y += Tile)
                {
                    p.MoveTo(new Vector2(x, y - 9));
                    p.LineTo(new Vector2(x + 6, y));
                    p.LineTo(new Vector2(x, y + 9));
                    p.LineTo(new Vector2(x - 6, y));
                    p.ClosePath();
                }
            }
            p.Stroke();
        }
    }

    /// <summary>The back of a card.</summary>
    internal sealed class CardBack : VisualElement
    {
        public CardBack(string classes)
        {
            usageHints = UsageHints.DynamicTransform;
            pickingMode = PickingMode.Ignore;
            this.With("card card-back " + classes);
            generateVisualContent += Draw;
        }

        private void Draw(MeshGenerationContext context)
        {
            Rect r = contentRect;
            Painter2D p = context.painter2D;
            p.strokeColor = new Color32(0xF5, 0xC4, 0x43, 150);
            p.lineWidth = 1;
            for (int i = 0; i < 3; i++)
            {
                Vector2 half = r.size * (.38f - i * .12f);
                p.BeginPath();
                p.MoveTo(r.center + new Vector2(0, -half.y));
                p.LineTo(r.center + new Vector2(half.x, 0));
                p.LineTo(r.center + new Vector2(0, half.y));
                p.LineTo(r.center + new Vector2(-half.x, 0));
                p.ClosePath();
                p.Stroke();
            }
        }
    }

    /// <summary>A drawn face, sent by a player or shown by a bot. It jumps up on the player's picture for a moment.</summary>
    internal sealed class Face : VisualElement
    {
        private const long VisibleMs = 2200;

        private TableTalk _face = TableTalk.FaceSmile;
        private IVisualElementScheduledItem _hide;

        public Face(string classes = "face")
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList(classes);
            generateVisualContent += Draw;
            if (classes == "face") style.display = DisplayStyle.None;
        }

        /// <summary>A still face for a button.</summary>
        public Face(TableTalk face, string classes) : this(classes) => _face = face;

        public static TableTalk? Of(Reaction reaction) => reaction switch
        {
            Reaction.Happy => TableTalk.FaceSmile,
            Reaction.Shocked => TableTalk.FaceWow,
            Reaction.Sad => TableTalk.FaceSad,
            _ => (TableTalk?)null,
        };

        public void Show(TableTalk face)
        {
            _face = face;
            style.display = DisplayStyle.Flex;
            RemoveFromClassList("face-up");
            schedule.Execute(() => AddToClassList("face-up"));
            MarkDirtyRepaint();
            _hide?.Pause();
            _hide = schedule.Execute(() => style.display = DisplayStyle.None);
            _hide.ExecuteLater(VisibleMs);
        }

        private void Draw(MeshGenerationContext context)
        {
            float r = Mathf.Min(contentRect.width, contentRect.height) / 2;
            Vector2 c = contentRect.center;
            Painter2D p = context.painter2D;
            var ink = new Color32(0x3B, 0x24, 0x06, 255);
            void Dot(Vector2 at, float radius, Color color)
            {
                p.fillColor = color;
                p.BeginPath();
                p.Arc(at, radius, 0, 360);
                p.Fill();
            }
            void Bow(float x, float y, float radius, float from, float to)
            {
                p.BeginPath();
                p.Arc(c + new Vector2(x, y) * r, radius * r, from, to);
                p.Stroke();
            }
            Dot(c, r, new Color32(0xFF, 0xD2, 0x4A, 255));
            p.strokeColor = ink;
            p.lineWidth = r * .15f;
            p.lineCap = LineCap.Round;
            if (_face == TableTalk.FaceLaugh)
            {
                Bow(-.36f, -.12f, .18f, 200, 340);
                Bow(.36f, -.12f, .18f, 200, 340);
                p.fillColor = ink;
                p.BeginPath();
                p.Arc(c + new Vector2(0, r * .12f), r * .55f, 0, 180);
                p.ClosePath();
                p.Fill();
                return;
            }
            Dot(c + new Vector2(-r * .35f, -r * .2f), r * .13f, ink);
            Dot(c + new Vector2(r * .35f, -r * .2f), r * .13f, ink);
            if (_face == TableTalk.FaceWow) Dot(c + new Vector2(0, r * .4f), r * .24f, ink);
            else if (_face == TableTalk.FaceSad) Bow(0, .8f, .45f, 215, 325);
            else Bow(0, .05f, .5f, 25, 155);
        }
    }

    /// <summary>Paper pieces that fall over the table for a moment and then remove themselves.</summary>
    internal sealed class Confetti : VisualElement
    {
        private const int Pieces = 46;
        private const float Seconds = 1.6f;
        private static readonly Color[] Colours = { Palette.Gold, Palette.Lavender, Palette.Text, new Color32(0xFF, 0x7A, 0x7A, 255), new Color32(0x5E, 0xE0, 0xB4, 255) };

        private readonly float _start = Time.realtimeSinceStartup;
        private readonly (float x, float delay, float speed, float turn)[] _pieces;

        public Confetti()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("fill");
            _pieces = Enumerable.Range(0, Pieces).Select(_ => (UnityEngine.Random.value, UnityEngine.Random.value * .35f, .7f + UnityEngine.Random.value * .7f, UnityEngine.Random.value * 9)).ToArray();
            generateVisualContent += Draw;
            schedule.Execute(() =>
            {
                MarkDirtyRepaint();
                if (Time.realtimeSinceStartup - _start > Seconds) RemoveFromHierarchy();
            }).Every(16);
        }

        private void Draw(MeshGenerationContext context)
        {
            float t = Time.realtimeSinceStartup - _start;
            Painter2D p = context.painter2D;
            for (int i = 0; i < _pieces.Length; i++)
            {
                (float x, float delay, float speed, float turn) = _pieces[i];
                float y = (t - delay) * speed;
                if (y < 0 || y > 1) continue;
                float angle = turn + t * 5;
                var centre = new Vector2(x * contentRect.width + Mathf.Sin(angle) * 10, y * contentRect.height);
                var along = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 5;
                Vector2 across = new Vector2(-along.y, along.x) * .55f;
                Color color = Colours[i % Colours.Length];
                color.a = Mathf.Clamp01((Seconds - t) * 3);
                p.fillColor = color;
                p.BeginPath();
                p.MoveTo(centre + along + across);
                p.LineTo(centre + along - across);
                p.LineTo(centre - along - across);
                p.LineTo(centre - along + across);
                p.ClosePath();
                p.Fill();
            }
        }
    }
}
