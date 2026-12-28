using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace Hayen
{
    /// <summary>The keyboard page: polling rate at the top left, then one tab per kind of setting. What a keyboard cannot do is not shown.</summary>
    public partial class MainWindow
    {
        Canvas board; readonly Dictionary<BoardKey, KeyCap> caps = new Dictionary<BoardKey, KeyCap>(); List<BoardKey> drawn; Pill kbFirm; TextBlock kbState, layerText, selText, curText, targetText; Round layerDown, layerUp; Pill read, write, undo, kbSave, kbRestore; Tap targetTap; Round prev, next;
        string boardKind, tab = "keys"; string[] tabs; Segments rate, tabBar; FrameworkElement boardBox, layerBox, pickBox, pairBox; readonly Dictionary<string, FrameworkElement[]> tabParts = new Dictionary<string, FrameworkElement[]>();
        class KeyCap : Tap
        {
            readonly SolidColorBrush fill = Ui.W(.10), ink = Ui.W(.92); bool on; readonly TextBlock text, note = Ui.Text("", 10, 1);
            public void Label(string s) { if (text.Text == s) return; text.Text = s; Fit(); AutomationProperties.SetName(this, L.F("{0} 키", s)); }
            /// <summary>A small second line, such as the actuation point.</summary>
            public void Note(string s) { if (note.Text == s) return; note.Text = s; Fit(); AutomationProperties.SetItemStatus(this, s); }
            /// <summary>Larger letters for tabs where the drawing itself is smaller.</summary>
            public void Big(bool v) { if (big == v) return; big = v; Fit(); }
            bool big; void Fit() { int n = text.Text.Length; text.FontSize = big ? n > 4 ? 14 : 17 : n > 4 ? 11 : 12.5; note.FontSize = big ? 15 : 10; text.Margin = new Thickness(0, 0, 0, note.Text == "" ? 0 : 19); }
            public KeyCap(string s, double w, double h) : base(10)
            {
                Width = w; Height = h; PressScale = .9; AutomationProperties.SetName(this, L.F("{0} 키", s)); Body.Children.Add(new Border { CornerRadius = new CornerRadius(10), Background = fill, BorderThickness = new Thickness(1), BorderBrush = new LinearGradientBrush(Ui.C(.30), Ui.C(.05), 90) });
                var t = Ui.Text(s, s.Length > 4 ? 11 : 12.5, 1, FontWeights.SemiBold); t.Foreground = note.Foreground = ink; note.Opacity = .8; t.HorizontalAlignment = note.HorizontalAlignment = HorizontalAlignment.Center; note.Margin = new Thickness(0, 21, 0, 0); Body.Children.Add(t); Body.Children.Add(note); text = t;
                MouseEnter += (a, b) => { if (!on) Motion.Colour(fill, Ui.C(.22), .12); }; MouseLeave += (a, b) => { if (!on) Motion.Colour(fill, Ui.C(.10), .45); };
            }
            public void Select(bool v) { if (v == on) return; on = v; Motion.Colour(fill, v ? Theme.Solid : Ui.C(.10)); Motion.Colour(ink, v ? Theme.OnSolid : Ui.C(.92)); if (v) Motion.Scale(this, 1, .6, Motion.Bouncy, 0, .86); }
        }
        string TabName(string t) { return t == "keys" ? "키 설정" : t == "light" ? "조명" : t == "rapid" ? (core.Mag == null || core.Mag.HasRapid ? "래피드 트리거" : "누름 깊이") : "SOCD"; }
        static string Mm(int um) { return (um / 1000.0).ToString(um % 100 == 0 ? "0.0" : "0.00") + " mm"; }

        void BuildKeyboard()
        {
            var bd = core.Board; boardKind = bd.Kind; tabs = new[] { bd.Remap ? "keys" : null, bd.Remap && bd.Keys == null || bd.Zones.Count > 0 ? "light" : null, bd.Mag != null ? "rapid" : null, bd.Mag != null && bd.Mag.MaxPairs > 0 ? "socd" : null }.Where(t => t != null).ToArray(); if (!tabs.Contains(tab)) tab = tabs.Contains("rapid") && !bd.Remap ? "rapid" : tabs[0]; tabParts.Clear();
            var g = Ui.Rows("Auto", "14", "*", "14", "Auto", "14", "Auto"); page["keyboard"] = g;
            // strip: polling rate first, tabs after it
            var strip = Ui.Cols("Auto", "*"); rate = null;
            if (bd.Rates.Length > 0)
            {
                rate = new Segments("폴링 레이트", bd.Rates.Select(v => v >= 1000 ? v / 1000 + "K" : v.ToString()).ToArray(), async i => await core.SetRate(core.Board.Rates[i])) { Width = bd.Rates.Length * 52 };
                var rg = new Glass(24, .045, .55, 18) { Height = 48 }; rg.Children.Add(Ui.Row(Ui.Icon("\uE945", 13, .85), Ui.Text("폴링 레이트", 13, .85, FontWeights.SemiBold).At(8, 0, 12, 1), rate).At(16, 0, 3)); strip.Children.Add(rg.At(0, 0, 12));
            }
            tabBar = new Segments("키보드", tabs.Select(TabName).ToArray(), i => ShowTab(tabs[i])) { Width = Math.Min(480, tabs.Length * 122), HorizontalAlignment = HorizontalAlignment.Left }; var tg = new Glass(24, .045, .55, 18) { Height = 48, HorizontalAlignment = HorizontalAlignment.Left }; tabBar.Margin = new Thickness(3, 0, 3, 0); tg.Children.Add(tabBar); strip.Children.Add(tg.Cell(1));
            // the drawing of the keyboard, shared by three tabs
            var top = new Glass(28, .045, .55, 30, true); boardBox = top; var r = Ui.Rows("Auto", "*").At(24, 12, 24, 14); top.Children.Add(r);
            var bar = Ui.Cols("*", "Auto"); bar.Height = 34; r.Children.Add(bar); kbState = Ui.Text("", 13.5, .72); bar.Children.Add(kbState);
            layerText = Ui.Text(L.F("레이어 {0}", 0), 14, 1, FontWeights.SemiBold); layerText.Width = 74; layerText.TextAlignment = TextAlignment.Center; layerDown = new Round("\uE76B", "이전 레이어", () => core.SetLayer(core.Layer - 1), 34, 10); layerUp = new Round("\uE76C", "다음 레이어", () => core.SetLayer(core.Layer + 1), 34, 10);
            layerBox = Ui.Row(layerDown, layerText.At(6, 0, 6), layerUp); pickBox = Ui.Row(new Pill("모두 선택", () => core.MarkAll(core.MagBase.Ids), false, 34), new Pill("WASD", () => core.MarkAll(new[] { "W", "A", "S", "D" }.Select(KeyId)), false, 34).At(8), new Pill("선택 해제", () => core.MarkAll(new int[0]), false, 34).At(8)); pairBox = Ui.Row(new Pill("A + D", () => Quick("A", "D"), false, 34, "\uE710"), new Pill("W + S", () => Quick("W", "S"), false, 34, "\uE710").At(8));
            bar.Children.Add(new Grid().Add(layerBox, pickBox, pairBox).Cell(1));
            board = new Canvas(); r.Children.Add(new Viewbox { Child = board, Stretch = Stretch.Uniform, Margin = new Thickness(0, 8, 0, 0) }.Cell(0, 1)); g.Add(strip, top.Cell(0, 2));
            BuildKeys(g); BuildLight(g); pairApply = null; if (bd.Mag != null) { BuildRapid(g, bd.Mag); if (bd.Mag.MaxPairs > 0) BuildSocd(g, bd.Mag); }
            foreach (var t in tabParts) foreach (var e in t.Value) if (e != boardBox) e.Visibility = Visibility.Collapsed; tab = tab ?? "keys"; Lay(); parts["keyboard"] = new FrameworkElement[] { strip }.Concat(tabParts[tab]).ToArray();
        }
        int KeyId(string label) { var k = core.Def.Keys.FirstOrDefault(x => core.KeyName(Magnet.Id(x)) == label); return k == null ? -1 : Magnet.Id(k); }
        void Lay()
        {
            foreach (var t in tabParts) foreach (var e in t.Value) e.Visibility = Visibility.Collapsed; foreach (var e in tabParts[tab]) e.Visibility = Visibility.Visible;
            layerBox.Visibility = tab == "keys" ? Visibility.Visible : Visibility.Collapsed; pickBox.Visibility = tab == "rapid" ? Visibility.Visible : Visibility.Collapsed; pairBox.Visibility = tab == "socd" ? Visibility.Visible : Visibility.Collapsed; tabBar.Select(Array.IndexOf(tabs, tab));
        }
        void ShowTab(string t)
        {
            if (t == tab) return; int dir = Array.IndexOf(tabs, t) > Array.IndexOf(tabs, tab) ? 1 : -1; bool kept = tabParts[tab].Contains(boardBox); tab = t; Lay(); parts["keyboard"] = new[] { parts["keyboard"][0] }.Concat(tabParts[t]).ToArray();
            double d = 0; foreach (var e in tabParts[t]) if (e != boardBox || !kept) { Motion.Rise(e, d, 22 * dir); d += .05; } core.MarkAll(t == "rapid" ? core.MagBase.Ids : new int[0]);
        }

        // ---- keys ----
        void BuildKeys(Grid g)
        {
            var mid = new Glass(28, .045, .55, 26, true).Cell(0, 4); var m = Ui.Cols("*", "Auto", "Auto").At(24, 16, 20, 16); mid.Children.Add(m);
            selText = Ui.Text("키를 선택하세요.", 17, 1, FontWeights.SemiBold); curText = Ui.Text("현재 값: 읽기 필요", 13, .68).At(0, 4); m.Children.Add(Ui.Col(selText, curText));
            targetText = Ui.Text("A", 14, 1, FontWeights.SemiBold); targetText.HorizontalAlignment = HorizontalAlignment.Center; targetTap = new PickTap(targetText); targetTap.Click += (s, e) => Palette();
            prev = new Round("\uE76B", "이전 키", () => core.SetTarget(Codes.Step(core.Target, -1)), 36, 10); next = new Round("\uE76C", "다음 키", () => core.SetTarget(Codes.Step(core.Target, 1)), 36, 10);
            m.Children.Add(Ui.Row(Ui.Text("바꿀 키", 12.5, .6).At(0, 0, 12), prev, targetTap.At(6, 0, 6), next).At(0, 0, 20).Cell(1));
            read = new Pill("현재 키 읽기", async () => await core.ReadKey()); write = new Pill("장비에 적용", async () => { if (core.Trusted) await core.WriteKey(); else await core.Trust(); }, true); m.Children.Add(Ui.Row(read.At(0, 0, 10), write).Cell(2));
            undo = new Pill("직전 변경 복구", async () => await core.UndoKey(), false, 42, "\uE7A7"); kbSave = new Pill("프로필 저장", async () => await core.SaveKeyboard()); kbRestore = new Pill("프로필 복원", async () => await core.RestoreKeyboard());
            var foot = Ui.Cols("Auto", "10", "Auto", "10", "Auto", "*", "Auto", "Auto").Cell(0, 6); foot.Add(undo, kbSave.Cell(2), kbRestore.Cell(4), Site(5), (via = new Pill("공식 VIA", () => Web(ViaUrl), false, 42, "\uE8A7")).Cell(6), (kbFirm = new Pill("펌웨어", () => Web(CidooUrl), false, 42, "\uE8A7").At(10)).Cell(7));
            g.Add(mid, foot); tabParts["keys"] = new FrameworkElement[] { boardBox, mid, foot };
        }
        Pill via;
        class PickTap : Tap { public PickTap(TextBlock t) : base(18) { Width = 116; Height = 36; AutomationProperties.SetName(this, L.T("바꿀 키 선택")); var g = new Glass(18, .1, .5, 11); g.React(this); Body.Children.Add(g); Body.Children.Add(t.At(8, 0, 8, 1)); } }

        // ---- lighting ----
        Segments zones; WrapPanel effects; TextBlock effectText; Bar bright, speed, hue, satur; Toggle many; Pill lightApply, lightReset; Border glow; FrameworkElement colourBox, manyBox; readonly List<Tap> swatches = new List<Tap>(); int zoneShown; readonly Dictionary<int, KeyCap> effectCaps = new Dictionary<int, KeyCap>();
        void EditLight(Func<Light, Light> f) { core.EditLight(f); }
        void BuildLight(Grid g)
        {
            var b = core.Board; var box = new Glass(28, .045, .55, 30, true).Cell(0, 2, 1, 3); zones = null; effects = null; effectCaps.Clear(); swatches.Clear(); zoneShown = Math.Min(core.ZoneAt, Math.Max(0, b.Zones.Count - 1));
            lightReset = new Pill("되돌리기", () => EditLight(l => core.Board.Lights[core.ZoneAt]), false, 42, "\uE7A7"); lightApply = new Pill("장비에 적용", async () => { if (core.Board.View) Web(core.Board.Url); else if (core.Trusted) await core.ApplyLight(); else await core.Trust(); }, true); var foot = Ui.Cols("Auto", "*", "Auto").Cell(0, 6); foot.Add(lightReset, Site(1), lightApply.Cell(2)); g.Add(box, foot); tabParts["light"] = new FrameworkElement[] { box, foot };
            if (b.Zones.Count == 0)
            {
                var t1 = Ui.Text("앱에서 바꿀 수 있는 조명이 없습니다", 18, 1, FontWeights.SemiBold); var t2 = Ui.Text("이 키보드는 조명 정보를 알려 주지 않습니다. 키보드의 Fn 단축키나 공식 프로그램을 이용하세요.", 13.5, .68).At(0, 8); t1.HorizontalAlignment = t2.HorizontalAlignment = HorizontalAlignment.Center; var none = Ui.Col(Ui.Icon("\uE793", 44, .85).At(0, 0, 0, 18), t1, t2); none.VerticalAlignment = VerticalAlignment.Center; box.Children.Add(none); g.Children.Remove(foot); tabParts["light"] = new FrameworkElement[] { box }; return;
            }
            var z = b.Zones[zoneShown]; var two = Ui.Cols("*", "28", "330").At(24, 20, 26, 20); box.Children.Add(two); var left = Ui.Rows("Auto", "*"); two.Children.Add(left);
            var head = Ui.Cols("*", "Auto"); head.Height = 42; head.Children.Add(Ui.Text(z.HasEffect ? "효과" : "조명", 16, 1, FontWeights.SemiBold)); if (!z.HasEffect) { var only = Ui.Text("효과는 키보드에 저장된 그대로 유지됩니다.", 13.5, .62); only.HorizontalAlignment = HorizontalAlignment.Center; only.VerticalAlignment = VerticalAlignment.Center; left.Children.Add(only.Cell(0, 1)); } if (b.Zones.Count > 1) { zones = new Segments("조명", b.Zones.Select(x => x.Name).ToArray(), i => { core.PickZone(i); quiet = true; Restyle(); }) { Width = 250 }; head.Children.Add(zones.Cell(1)); zones.Select(zoneShown); } left.Children.Add(head);
            effectText = Ui.Text("", 22, 1, FontWeights.SemiBold);
            if (z.Values != null)
            {
                effects = new WrapPanel(); foreach (int v in z.Values) { int val = v; string n = L.T(z.EffectName(v)); var k = new KeyCap(n, Math.Max(76, n.Sum(ch => ch > 0x2E00 ? 13 : 7.4) + 26), 38) { Margin = new Thickness(0, 0, 8, 8) }; AutomationProperties.SetName(k, n); k.Click += (s, e) => EditLight(l => { l.Effect = val; return l; }); effectCaps[v] = k; effects.Children.Add(k); }
                left.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false, Content = effects, Margin = new Thickness(-4, 6, 0, 0), Padding = new Thickness(4) }.Cell(0, 1));
            }
            else if (z.HasEffect)
            {
                effectText.MinWidth = 120; effectText.TextAlignment = TextAlignment.Center; var pick = Ui.Row(new Round("\uE76B", "이전 효과", () => EditLight(l => { l.Effect = z.StepEffect(l.Effect, -1); return l; }), 42), effectText.At(18, 0, 18), new Round("\uE76C", "다음 효과", () => EditLight(l => { l.Effect = z.StepEffect(l.Effect, 1); return l; }), 42)); pick.HorizontalAlignment = HorizontalAlignment.Center;
                var why = Ui.Text("효과 이름을 알려 주지 않는 키보드라서 번호로 표시합니다.", 12.5, .62).At(0, 18); why.HorizontalAlignment = HorizontalAlignment.Center; why.TextWrapping = TextWrapping.Wrap; why.TextAlignment = TextAlignment.Center; var col = Ui.Col(pick, why); col.VerticalAlignment = VerticalAlignment.Center; left.Children.Add(col.Cell(0, 1));
            }
            // preview, then sliders
            var right = Ui.Rows("*", "Auto", "Auto", "Auto", "Auto").Cell(2); two.Children.Add(right); var mini = Miniature(core.Def, true); glow = new Border { Width = mini.Width, Height = mini.Height, OpacityMask = new VisualBrush(mini) { Stretch = Stretch.Fill, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, mini.Width, mini.Height) } };
            mini.Measure(new Size(mini.Width, mini.Height)); mini.Arrange(new Rect(0, 0, mini.Width, mini.Height)); right.Children.Add(new Viewbox { Child = glow, Stretch = Stretch.Uniform, MaxHeight = 150, Margin = new Thickness(0, 0, 0, 14) });
            Func<int, int, string> percent = (v, max) => Math.Round(v * 100.0 / max) + "%"; bright = new Bar("밝기", 0, z.MaxBright, 1, v => EditLight(l => { l.Bright = v; return l; })); speed = new Bar("속도", 0, z.MaxSpeed, 1, v => EditLight(l => { l.Speed = v; return l; })); if (z.MaxBright > 20) bright.Show = v => percent(v, z.MaxBright); if (z.MaxSpeed > 20) speed.Show = v => percent(v, z.MaxSpeed);
            hue = new Bar("색상", 0, 255, 1, v => EditLight(l => { l.Hue = v; if (l.Sat == 0) l.Sat = 255; return l; })) { Show = v => Math.Round(v * 360 / 256.0) + "°" }; satur = new Bar("진하기", 0, 255, 1, v => EditLight(l => { l.Sat = v; return l; })) { Show = v => percent(v, 255) };
            right.Children.Add(bright.Box.Cell(0, 1)); if (z.HasSpeed) right.Children.Add(speed.Box.At(0, 6).Cell(0, 2));
            var cs = Ui.Col(hue.Box, satur.Box.At(0, 6)); var rainbow = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) }; for (int i = 0; i <= 6; i++) rainbow.GradientStops.Add(new GradientStop(Tinted(Math.Min(255, i * 43), 255), i / 6.0)); hue.Paint(rainbow);
            var row = Ui.Row(); foreach (var c in new[] { new[] { 0, 0 }, new[] { 0, 255 }, new[] { 21, 255 }, new[] { 43, 255 }, new[] { 85, 255 }, new[] { 128, 255 }, new[] { 170, 255 }, new[] { 200, 255 }, new[] { 234, 180 } }) { var q = c; var s = new Swatch(Tinted(q[0], q[1])); s.Click += (a, e) => EditLight(l => { l.Hue = q[0]; l.Sat = q[1]; l.Many = false; return l; }); swatches.Add(s); row.Children.Add(s.At(0, 0, 9)); } cs.Children.Add(row.At(0, 8)); colourBox = cs; if (z.HasColour) right.Children.Add(cs.At(0, 6).Cell(0, 4));
            many = new Toggle("여러 색 사용", () => EditLight(l => { l.Many = !l.Many; return l; })); manyBox = Ui.Cols("*", "Auto").Add(Ui.Text("여러 색 사용", 13, .75, FontWeights.SemiBold), many.Cell(1)); if (z.HasMany) right.Children.Add(manyBox.At(0, 4, 0, 2).Cell(0, 3));
        }
        static Color Tinted(int h, int s) { var c = Tint.Mix(h, s); return Color.FromRgb(c[0], c[1], c[2]); }
        class Swatch : Tap { public Swatch(Color c) : base(13) { Width = Height = 26; HoverScale = 1.12; AutomationProperties.SetName(this, c.ToString().Replace("#FF", "#")); Body.Children.Add(new Border { CornerRadius = new CornerRadius(13), Background = Ui.S(c), BorderBrush = Ui.W(.35), BorderThickness = new Thickness(1) }); } }
        void RefreshLight(bool idle)
        {
            var b = core.Board; if (b.Zones.Count == 0 || zoneShown >= b.Zones.Count || core.LightDraft.Count == 0) return; var z = b.Zones[zoneShown]; var l = core.LightDraft[zoneShown]; bool on = idle && core.Trusted; foreach (var e in effectCaps) { e.Value.Select(e.Key == l.Effect); e.Value.IsEnabled = on; } Ui.Swap(effectText, z.EffectName(l.Effect));
            bright.Put(l.Bright); speed.Put(l.Speed); hue.Put(l.Hue); satur.Put(l.Sat); many.Set(l.Many); foreach (var e in new UIElement[] { bright, speed, many }) e.IsEnabled = on; colourBox.IsEnabled = hue.IsEnabled = satur.IsEnabled = on && !l.Many; colourBox.Opacity = l.Many ? .4 : 1;
            var tint = Tinted(l.Hue, l.Sat); satur.Paint(new LinearGradientBrush(Colors.White, Tinted(l.Hue, 255), 0)); bool off = z.EffectName(l.Effect) == "꺼짐"; double level = off ? .12 : .25 + .75 * l.Bright / z.MaxBright; Brush fill = Ui.S(!z.HasColour ? Theme.Ink(1) : tint); if (l.Many) { var r = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, .3) }; for (int i = 0; i <= 6; i++) r.GradientStops.Add(new GradientStop(Tinted(Math.Min(255, i * 43), 230), i / 6.0)); fill = r; } if (off) fill = Ui.W(1);
            glow.Background = fill; glow.Opacity = level; lightReset.IsEnabled = idle && core.LightDirty; Rename(lightApply, ApplyName); lightApply.IsEnabled = idle && (!core.Trusted || core.LightDirty);
        }

        // ---- switches ----
        Bar act, rel, down, up, topDead, bottomDead; Toggle rapid; Pill magApply, magReset, magSave, magLoad, pairApply, pairReset, pairAdd; TextBlock pairA, pairB; Segments pairMode; WrapPanel pairList; string pairsKey; int modeAt;
        void EditTune(Func<Tune, Tune> f) { core.EditTune(f); }
        void BuildRapid(Grid g, Magnet m)
        {
            var box = new Glass(28, .045, .55, 28, true) { Height = 166 }.Cell(0, 4); bool dead = m.HasTop || m.HasBottom; var c = (dead ? Ui.Cols("*", "36", "1.15*", "36", "*") : Ui.Cols("*", "44", "1.4*")).At(26, 12, 26, 8); box.Children.Add(c); Func<string, TextBlock> title = s => Ui.Text(s, 15, 1, FontWeights.SemiBold); Func<Bar, Bar> mm = b => { b.Show = Mm; return b; };
            act = mm(new Bar("입력 지점", m.MinAct, m.MaxAct, m.Step, v => EditTune(t => { t.Act = v; return t; }))); rel = mm(new Bar("해제 지점", m.MinAct, m.MaxAct, m.Step, v => EditTune(t => { t.Rel = v; if (t.Act < v) t.Act = v; return t; }))); int low = (m.MinRt + m.RtStep - 1) / m.RtStep * m.RtStep;
            down = mm(new Bar(m.OneRt ? "감도" : "누를 때 감도", low, Math.Min(m.MaxRt, 2500), m.RtStep, v => EditTune(t => { t.Down = v; return t; }))); up = mm(new Bar("뗄 때 감도", low, Math.Min(m.MaxRt, 2500), m.RtStep, v => EditTune(t => { t.Up = v; return t; }))); topDead = mm(new Bar("위쪽 (떼는 끝)", 0, Math.Max(100, m.MaxDead), m.Step, v => EditTune(t => { t.Top = v; return t; }))); bottomDead = mm(new Bar("아래쪽 (누르는 끝)", 0, Math.Max(100, m.MaxDead), m.Step, v => EditTune(t => { t.Bottom = v; return t; })));
            rapid = new Toggle("래피드 트리거", () => EditTune(t => { t.Rapid = !core.Shown.Rapid; return t; })); var a = Ui.Col(new Grid { Height = 34 }.Add(title("누름 깊이")), act.Box.At(0, 6)); if (m.HasRelease) a.Children.Add(rel.Box.At(0, 4)); else { var tip = Ui.Text("숫자가 작을수록 살짝만 눌러도 입력됩니다.", 12.5, .62).At(0, 10); tip.TextWrapping = TextWrapping.Wrap; a.Children.Add(tip); }
            c.Add(a, Ui.Col(Ui.Cols("*", "Auto").Add(title("래피드 트리거"), rapid.At(0, 1, 0, 1).Cell(1)), down.Box.At(0, 6), up.Box.At(0, 4)).Cell(2)); if (m.OneRt) up.Box.Visibility = Visibility.Collapsed; if (m.AlwaysRapid) rapid.Visibility = Visibility.Hidden; if (!m.HasRapid) c.Children[1].Visibility = Visibility.Hidden; if (dead) { var d = Ui.Col(new Grid { Height = 34 }.Add(title("데드존"))); if (m.HasTop) d.Children.Add(topDead.Box.At(0, 6)); if (m.HasBottom) d.Children.Add(bottomDead.Box.At(0, 4)); c.Children.Add(d.Cell(4)); }
            magSave = new Pill("프로필 저장", core.SaveSwitches); magLoad = new Pill("프로필 불러오기", core.LoadSwitches); magReset = new Pill("되돌리기", core.ResetSwitches, false, 42, "\uE7A7"); magApply = new Pill("장비에 적용", ApplyMag, true); var foot = Ui.Cols("Auto", "10", "Auto", "10", "Auto", "*", "Auto").Cell(0, 6); foot.Add(magSave, magLoad.Cell(2), magReset.Cell(4), Site(5), magApply.Cell(6));
            g.Add(box, foot); tabParts["rapid"] = new FrameworkElement[] { boardBox, box, foot };
        }
        /// <summary>A way to the maker's own page beside the apply button, for whatever Hayen does not offer.</summary>
        UIElement Site(int column) { var b = core.Board; if (b.Url == null || b.View) return new Border(); return new Pill("공식 설정 열기", () => Web(b.Url), false, 42, "\uE8A7") { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(10, 0, 10, 0) }.Cell(column); }
        string ApplyName { get { return core.Board.View ? "공식 설정 열기" : core.Trusted ? "장비에 적용" : "변경 허용"; } }
        async void ApplyMag() { if (core.Board.View) Web(core.Board.Url); else if (core.Trusted) await core.ApplySwitches(); else await core.Trust(); }
        void Quick(string a, string b) { int x = KeyId(a), y = KeyId(b); if (x >= 0 && y >= 0) core.AddPair(x, y, modeAt); }
        static Border Slot(TextBlock t) { t.HorizontalAlignment = HorizontalAlignment.Center; return new Border { MinWidth = 64, Height = 40, Padding = new Thickness(12, 0, 12, 0), CornerRadius = new CornerRadius(12), Background = Ui.W(.10), BorderBrush = Ui.W(.18), BorderThickness = new Thickness(1), Child = t }; }
        void BuildSocd(Grid g, Magnet m)
        {
            var box = new Glass(28, .045, .55, 28, true) { Height = 166 }.Cell(0, 4); var c = Ui.Rows("Auto", "Auto", "*").At(24, 12, 20, 6); box.Children.Add(c); pairsKey = null; modeAt = Math.Min(modeAt, m.Modes.Length - 1);
            pairA = Ui.Text("—", 15, 1, FontWeights.SemiBold); pairB = Ui.Text("—", 15, 1, FontWeights.SemiBold); pairAdd = new Pill("짝 추가", () => core.AddPair(modeAt), false, 40, "\uE710"); var tip = Ui.Text("반대 방향 키 두 개를 고르면 동시에 눌렀을 때 하나만 입력됩니다. 일부 게임은 SOCD 사용을 금지합니다.", 12.5, .66).At(16, 0, 14); tip.TextWrapping = TextWrapping.Wrap;
            var line = Ui.Cols("Auto", "*", "Auto"); line.Add(Ui.Row(Slot(pairA), Ui.Icon("\uE8AB", 14, .8).At(10, 0, 10), Slot(pairB)), tip.Cell(1), pairAdd.Cell(2)); c.Children.Add(line);
            pairMode = new Segments("우선순위", m.Modes, i => { modeAt = i; pairMode.Select(i); }); pairMode.Select(modeAt); if (m.Modes.Length > 1) c.Children.Add(pairMode.At(0, 10).Cell(0, 1));
            pairList = new WrapPanel(); c.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false, Content = pairList, Margin = new Thickness(0, 10, 0, 0) }.Cell(0, 2));
            pairReset = new Pill("되돌리기", core.ResetSwitches, false, 42, "\uE7A7"); pairApply = new Pill("장비에 적용", ApplyMag, true); var foot = Ui.Cols("Auto", "*", "Auto").Cell(0, 6); foot.Add(pairReset, Site(1), pairApply.Cell(2)); g.Add(box, foot); tabParts["socd"] = new FrameworkElement[] { boardBox, box, foot };
        }
        void DrawPairs(bool on)
        {
            var l = core.MagDraft.Pairs; string k = on + string.Join("|", l.Select(p => p.A + "," + p.B + "," + p.Mode)); if (k == pairsKey) return; pairsKey = k; pairList.Children.Clear(); if (l.Count == 0) { pairList.Children.Add(Ui.Text("등록된 짝이 없습니다.", 13, .6).At(2, 8)); return; }
            foreach (var p in l) { var pair = p; var x = new Round("\uE8BB", core.KeyName(p.A) + " + " + core.KeyName(p.B) + " " + L.T("삭제"), () => core.DropPair(pair), 24, 8) { IsEnabled = on }; var t = Ui.Row(Ui.Text(core.KeyName(p.A) + " ↔ " + core.KeyName(p.B), 13.5, 1, FontWeights.SemiBold), Ui.Text(core.Mag.Modes[p.Mode], 12.5, .68).At(10, 0, 10), x); pairList.Children.Add(new Border { CornerRadius = new CornerRadius(17), Background = Ui.W(.10), Padding = new Thickness(14, 5, 6, 5), Margin = new Thickness(0, 0, 8, 8), Child = t }); }
        }
        void RefreshMagnet(bool idle)
        {
            if (core.Mag == null || act == null) return; bool free = core.Trusted, on = idle && free, dirty = core.MagDirty; var t = core.Shown; bool any = core.Marked.Count > 0;
            act.Put(t.Act); rel.Put(t.Rel); down.Put(t.Down); up.Put(t.Up); topDead.Put(t.Top); bottomDead.Put(t.Bottom); rapid.Set(t.Rapid); foreach (var e in new UIElement[] { act, rel, topDead, bottomDead, rapid }) e.IsEnabled = on && any; down.IsEnabled = up.IsEnabled = on && any && t.Rapid;
            foreach (var p in new[] { magApply, pairApply }.Where(p => p != null)) { Rename(p, ApplyName); p.IsEnabled = idle && (!free || dirty); } bool changed = !core.MagDraft.Same(core.MagBase); magReset.IsEnabled = idle && changed; if (pairApply != null) pairReset.IsEnabled = idle && changed; magSave.IsEnabled = idle && !dirty; magLoad.IsEnabled = on; if (pairApply == null) return;
            var m = tab == "socd" ? core.Marked.ToArray() : new int[0]; Ui.Swap(pairA, m.Length > 0 ? core.KeyName(m[0]) : "—"); Ui.Swap(pairB, m.Length > 1 ? core.KeyName(m[1]) : "—"); pairAdd.IsEnabled = on && m.Length == 2; pairMode.IsEnabled = on; pairBox.IsEnabled = on; DrawPairs(on);
        }

        // ---- shared ----
        void DrawBoard()
        {
            if (drawn == core.Def.Keys) return; drawn = core.Def.Keys; board.Children.Clear(); caps.Clear(); const double U = 58; board.Width = core.Def.Units * U; board.Height = core.Def.Height * U;
            foreach (var k in drawn)
            {
                var key = k; var c = new KeyCap(core.LabelOf(k), Math.Max(12, k.W * U - 7), Math.Max(12, k.H * U - 7)); c.Click += (s, e) => { if (tab == "keys") core.Pick(key); else core.Mark(key, tab == "socd"); }; caps[k] = c;
                var seat = new Grid { Children = { c } }; Canvas.SetLeft(seat, k.X * U + 3.5); Canvas.SetTop(seat, k.Y * U + 3.5); if (k.R != 0) seat.RenderTransform = new RotateTransform(k.R, (k.RX - k.X) * U - 3.5, (k.RY - k.Y) * U - 3.5); board.Children.Add(seat);
            }
        }
        /// <summary>Keys pop in as a diagonal wave. Keys that move together share one clock.</summary>
        void Cascade()
        {
            DrawBoard(); if (tab == "rapid" && core.Marked.Count == 0) core.MarkAll(core.MagBase.Ids); if (Motion.Reduced) return;
            foreach (var wave in caps.GroupBy(p => (int)((p.Key.X + p.Key.Y * 2) / 2)))
            {
                double d = .1 + wave.Key * .034; var fade = Motion.Clock(0, 1, .28, Motion.Smooth, d); var pop = Motion.Clock(.6, 1, .6, Motion.Soft, d);
                foreach (var p in wave) { var x = Motion.Rig(p.Value); p.Value.ApplyAnimationClock(OpacityProperty, fade); x.S.ApplyAnimationClock(ScaleTransform.ScaleXProperty, pop); x.S.ApplyAnimationClock(ScaleTransform.ScaleYProperty, pop); }
            }
        }
        void RefreshKeyboard()
        {
            DrawBoard(); bool idle = !core.Busy, kb = core.Kb != null && idle, free = core.Trusted, mag = core.Mag != null;
            foreach (var c in caps)
            {
                int id = Magnet.Id(c.Key), i = mag ? core.MagDraft.Find(id) : -1; c.Value.Big(tab != "keys"); c.Value.Label(tab == "keys" ? core.LabelOf(c.Key) : core.KeyName(id)); c.Value.Select(tab == "keys" ? c.Key == core.Selected : core.Marked.Contains(id));
                var pair = tab == "socd" ? core.MagDraft.Pairs.FirstOrDefault(p => p.Uses(id)) : null; c.Value.Note(tab == "rapid" && i >= 0 ? (core.MagDraft.Tunes[i].Act / 1000.0).ToString("0.0#") : pair != null ? "↔ " + core.KeyName(pair.A == id ? pair.B : pair.A) : "");
            }
            string state = tab == "rapid" ? core.Marked.Count == 0 ? L.T("바꿀 키를 선택하세요. 여러 개를 고를 수 있습니다.") : L.F("키 {0}개 선택됨", core.Marked.Count) : tab == "socd" ? L.T("짝으로 묶을 키 두 개를 차례로 누르세요.") : (string)core.KbStatus; if (core.Kb != null && !free) state = L.T("보기 전용") + " · " + core.KbStatus; Ui.Swap(kbState, state);
            Ui.Swap(layerText, L.F("레이어 {0}", core.Layer)); layerDown.IsEnabled = core.Layer > 0; layerUp.IsEnabled = core.Layer < core.Layers - 1; if (rate != null) { rate.Select(Array.IndexOf(core.Board.Rates, core.Board.Rate)); rate.IsEnabled = kb && free; rate.Opacity = free ? 1 : .5; }
            Ui.Swap(selText, core.Selected == null ? "키를 선택하세요." : string.Format("{0} · Matrix {1},{2}", core.LabelOf(core.Selected), core.Selected.Row, core.Selected.Col));
            Ui.Swap(curText, core.Current < 0 ? "현재 값: 읽기 필요" : L.F("현재 값: {0} (0x{1:X4})", Codes.Name(core.Current), core.Current)); Ui.Swap(targetText, Codes.Name(core.Target));
            read.IsEnabled = kb && core.Selected != null; Rename(write, free ? "장비에 적용" : "변경 허용"); write.IsEnabled = kb && (!free || core.Selected != null && Codes.Basic(core.Current)); undo.IsEnabled = kb && core.CanUndo; kbSave.IsEnabled = kb; kbRestore.IsEnabled = kb && free; kbFirm.Visibility = core.Def.Builtin ? Visibility.Visible : Visibility.Collapsed; via.Visibility = core.Kb != null && core.Kb.IsVia ? Visibility.Visible : Visibility.Collapsed;
            if (core.Kb != null) { RefreshLight(idle); RefreshMagnet(idle); }
        }
    }
}
