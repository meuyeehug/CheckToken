using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using D = System.Collections.Generic.Dictionary<string, object>;
partial class Meter
{
    static bool fetching, bazeUnauthorized;
    static D creditData;
    static string Units(D d, string field)
    {
        if (!d.ContainsKey(field) || d[field] == null)
            throw new InvalidDataException();
        return Math.Round(Convert.ToDecimal(d[field]), 0, MidpointRounding.AwayFromZero)
            .ToString("#,##0", System.Globalization.CultureInfo.InvariantCulture);
    }
    static void SetBalance(D response)
    {
        var t = (D)response["total"];
        foreach (string name in new[] { "monthly_allocated", "org_granted", "purchased", "total" })
        {
            var group = (D)response[name];
            foreach (var f in new[] { "quota", "used", "remaining" })
                Amount(group, f);
        }
        balance = Amount(t, "remaining");
        creditTime = DateTime.Now.ToString("HH:mm:ss");
        creditTip = "전체 " + Amount(t, "quota") + " 크레딧\n사용 " + Amount(t, "used") + " 크레딧\n" +
                    creditTime + " 조회 · 작업 변화 시 및 15초마다 갱신";
        creditData = response;
        bazeUnauthorized = false;
    }
    static bool LowCredits(D d)
    {
        decimal quota = Convert.ToDecimal(d["quota"]);
        return quota > 0 && d["remaining"] != null && Convert.ToDecimal(d["remaining"]) <= quota * (LowPercent / 100m);
    }
    static void CreditRow(StackPanel panel, string label, D d, int color)
    {
        var row = new Grid { Margin = new Thickness(0, 6, 0, 0) };
        row.Children.Add(Text(label, 11, 3, false));
        var numbers = new StackPanel { Orientation = Orientation.Horizontal,
                                       HorizontalAlignment = HorizontalAlignment.Right };
        bool low = LowCredits(d);
        var used = Text(Units(d, "used"), 12, 2, true);
        if (low)
            used.Foreground = WarningInk();
        numbers.Children.Add(used);
        numbers.Children.Add(Text(" / " + Units(d, "quota"), 11, 3, false));
        row.Children.Add(numbers);
        var quota = Convert.ToDouble(d["quota"]);
        var fraction = quota > 0 ? Math.Max(0, Math.Min(1, Convert.ToDouble(d["used"]) / quota)) : 0;
        var bar = new Grid { Height = 4, Margin = new Thickness(0, 4, 0, 1) };
        bar.Children.Add(new Border { CornerRadius = new CornerRadius(2), Background = Ink(6) });
        bar.Children.Add(new Border { CornerRadius = new CornerRadius(2), Background = low ? WarningInk() : Ink(color),
                                      HorizontalAlignment = HorizontalAlignment.Left, Width = 252 * fraction });
        var tip = label + "\n사용 " + Amount(d, "used") + " / " + Amount(d, "quota") + "\n잔여 " +
                  Amount(d, "remaining");
        if (S(d, "renewal_date").Length >= 10)
            tip += "\n갱신 " + S(d, "renewal_date").Substring(0, 10);
        row.ToolTip = bar.ToolTip = tip;
        panel.Children.Add(row);
        panel.Children.Add(bar);
    }
    static string balance = "조회 중…", creditTime = "", creditTip = "";
    static string Amount(D d, string field)
    {
        if (!d.ContainsKey(field) || d[field] == null)
            throw new InvalidDataException();
        return Convert.ToDecimal(d[field]).ToString("#,##0.00", System.Globalization.CultureInfo.InvariantCulture);
    }
    static async void RefreshCredits()
    {
        if (!baze || fetching || bazeConfiguring)
            return;
        fetching = true;
        int generation = bazeCredentialGeneration;
        plans[3].Begin(DateTime.UtcNow);
        bool success = false;
        try
        {
            D result = await Task.Run(() => Credits());
            if (generation != bazeCredentialGeneration) return;
            SetBalance(result);
            success = true;
        }
        catch (BazeCreditException e)
        {
            if (generation != bazeCredentialGeneration) return;
            bazeUnauthorized = e.Unauthorized;
            if (bazeUnauthorized) balance = "인증 실패 (401)";
            else balance = creditData == null ? "연결 확인" : Amount((D)creditData["total"], "remaining");
            creditTip = e.Message;
        }
        catch (Exception)
        {
            if (generation != bazeCredentialGeneration) return;
            bazeUnauthorized = false;
            balance = creditData == null ? "조회 실패" : Amount((D)creditData["total"], "remaining");
            creditTip = "BAZE API 키와 연결 상태를 확인하세요.";
        }
        finally
        {
            if (generation == bazeCredentialGeneration) plans[3].Finish(DateTime.UtcNow, success, 15);
            fetching = false;
            Draw();
        }
    }
    class Deck
    {
        public Grid viewport;
        public bool sourceLabels;
        public Dictionary<string, Deck> rows = new Dictionary<string, Deck>();
        public bool closing;
        public void Hide()
        {
            rows.Clear();
            viewport = null;
            closing = false;
            Sync(new Chat[0]);
        }
        public double initialHeight;
        public List<string> ids = new List<string>();
        public string current = "";
        public DateTime deadline;
        public Chat outgoing;
        public Chat selected;
        public Dictionary<string, string> previous = new Dictionary<string, string>();
        Dictionary<string, int> counts = new Dictionary<string, int>();
        public HashSet<string> pending = new HashSet<string>();
        public string playing = "";
        public DateTime began;
        public string entering = "";
        public DateTime arrived;
        public bool expand;
        Dictionary<string, string> turns = new Dictionary<string, string>();
        public void Sync(Chat[] rows)
        {
            var states = new Dictionary<string, string>();
            var nextTurns = new Dictionary<string, string>();
            var nextCounts = new Dictionary<string, int>();
            Chat incoming = null, alert = null;
            foreach (var c in rows)
            {
                string prior, oldTurn;
                bool known = previous.TryGetValue(c.id, out prior);
                bool newTurn = c.turn != "" && turns.TryGetValue(c.id, out oldTurn) && c.turn != oldTurn;
                if (Attention(c.state) && (newTurn || prior != c.state) &&
                    (known || Running(c) || c.last > DateTime.UtcNow.AddSeconds(-35)) &&
                    (alert == null || c.last > alert.last)) alert = c;
                bool started = c.state == "작업 중" && (!known || newTurn || prior == "완료" || prior == "중단" ||
                                                        prior == "오류" || prior == "열림");
                if (started || (!known && c.state == "열림"))
                {
                    if (incoming == null || (!Running(incoming) && started) ||
                        (Running(incoming) == started && c.start > incoming.start))
                        incoming = c;
                }
                nextTurns[c.id] = c.turn;
                bool browser = this == chatDeck || this == bazeDeck;
                bool resumed = browser && !known && c.start != default(DateTime)
                               && (DateTime.UtcNow - c.last).TotalSeconds < 5;
                int count;
                bool more = counts.TryGetValue(c.id, out count) && c.votes > count && c.turn == "";
                bool transitioned = Asking(prior) || prior == "작업 중" || prior == "응답 대기" ||
                    (browser && (prior == "열림" || prior == "상태 미확인" || prior == "확인 중" ||
                                 (prior == "완료" && (newTurn || more))));
                if (c.state == "완료" && (resumed || (known && transitioned)))
                    pending.Add(c.id);
                nextCounts[c.id] = c.votes;
                states[c.id] = c.state;
            }
            counts = nextCounts;
            turns = nextTurns;
            bool hold = playing == current && playing != "" && states.ContainsKey(current) &&
                        states[current] == "완료" && DateTime.UtcNow < began.AddSeconds(4);
            if (incoming != null && !hold)
            {
                expand = previous.Count == 0;
                current = entering = incoming.id;
                arrived = DateTime.UtcNow;
                deadline = arrived.AddSeconds(10);
                outgoing = null;
            }
            previous = states;
            pending.RemoveWhere(id => !states.ContainsKey(id) || states[id] != "완료");
            ids.RemoveAll(id => !rows.Any(c => c.id == id));
            foreach (var c in rows)
                if (!ids.Contains(c.id))
                    ids.Add(c.id);
            if (alert != null)
            {
                if (current != alert.id) outgoing = selected;
                current = alert.id;
                entering = "";
                deadline = DateTime.UtcNow.AddSeconds(10);
                began = DateTime.UtcNow;
            }
            else if (!hold && pending.Count > 0 && !(states.ContainsKey(current) &&
                     Attention(states[current]) && DateTime.UtcNow < began.AddSeconds(4)))
            {
                string ready = ids.First(pending.Contains);
                if (ready != current)
                    outgoing = selected;
                current = ready;
                deadline = DateTime.UtcNow.AddSeconds(10);
            }
            if (!ids.Contains(current))
            {
                current = ids.FirstOrDefault() ?? "";
                deadline = DateTime.UtcNow.AddSeconds(10);
            }
            if (ids.Count < 2)
                deadline = DateTime.MinValue;
            else if (deadline == DateTime.MinValue)
                deadline = DateTime.UtcNow.AddSeconds(10);
            selected = rows.FirstOrDefault(c => c.id == current);
            if (current != entering || selected == null || selected.state == "완료" || selected.state == "중단" ||
                selected.state == "오류")
                entering = "";
            if (playing != current || selected == null || selected.state != "완료")
                playing = "";
            if (pending.Remove(current))
            {
                playing = current;
                began = DateTime.UtcNow;
                if (ids.Count > 1 && deadline < began.AddSeconds(2))
                    deadline = began.AddSeconds(2);
            }
        }
        public bool Next(bool force)
        {
            bool queued = pending.Count > 0 && DateTime.UtcNow >= began.AddSeconds(4);
            if (ids.Count < 2 || (!force && !queued && DateTime.UtcNow < deadline))
                return false;
            outgoing = selected;
            current = queued ? ids.First(pending.Contains) : ids[(ids.IndexOf(current) + 1) % ids.Count];
            deadline = DateTime.UtcNow.AddSeconds(10);
            return true;
        }
    }
    static Deck bazeDeck = new Deck();
    static void Animate(Animatable target, DependencyProperty prop, double a, double b, int ms, int delay,
                        double elapsed)
    {
        var animation = new DoubleAnimation(a, b, TimeSpan.FromMilliseconds(ms)) {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            BeginTime = TimeSpan.FromMilliseconds(delay - elapsed)
        };
        target.BeginAnimation(prop, animation);
    }
    static FrameworkElement Done(Deck deck, Chat c)
    {
        return CompletionBadge(deck.playing == c.id, (DateTime.UtcNow - deck.began).TotalMilliseconds);
    }
    static FrameworkElement CompletionBadge(bool playing, double elapsed)
    {
        var group =
            new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var badge = new Grid { Width = 20, Height = 20, Margin = new Thickness(0, 0, 3, 0) };
        var halo = new System.Windows.Shapes.Ellipse { Fill = Ink(4), Opacity = 0,
                                                       RenderTransformOrigin = new Point(.5, .5) };
        var scale = new ScaleTransform(1, 1);
        halo.RenderTransform = scale;
        badge.Children.Add(halo);
        var circle = new System.Windows.Shapes.Ellipse { Width = 17, Height = 17, Fill = Ink(4), Opacity = .25 };
        badge.Children.Add(circle);
        var pen = new System.Windows.Shapes.Path { Data = Geometry.Parse("M 5,10 L 8.5,13.5 L 15,6.5"),
                                                   Stroke = Ink(4),
                                                   StrokeThickness = 2,
                                                   StrokeStartLineCap = PenLineCap.Round,
                                                   StrokeEndLineCap = PenLineCap.Round,
                                                   StrokeLineJoin = PenLineJoin.Round,
                                                   StrokeDashArray = new DoubleCollection { 9, 10 } };
        badge.Children.Add(pen);
        group.Children.Add(badge);
        group.Children.Add(Text("완료", 12, 4, true));
        if (playing && elapsed < 1550 && SystemParameters.ClientAreaAnimation)
        {
            pen.StrokeDashOffset = 9;
            var stroke = new DoubleAnimation(9, 0, TimeSpan.FromMilliseconds(490)) {
                BeginTime = TimeSpan.FromMilliseconds(140 - elapsed),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut }
            };
            pen.BeginAnimation(System.Windows.Shapes.Shape.StrokeDashOffsetProperty, stroke);
            Animate(scale, ScaleTransform.ScaleXProperty, .65, 1.9, 960, 380, elapsed);
            Animate(scale, ScaleTransform.ScaleYProperty, .65, 1.9, 960, 380, elapsed);
            halo.BeginAnimation(UIElement.OpacityProperty,
                                new DoubleAnimation(.34, 0, TimeSpan.FromMilliseconds(960)) {
                                    BeginTime = TimeSpan.FromMilliseconds(380 - elapsed)
                                });
        }
        return group;
    }
    static Brush StatusInk(string state)
    {
        if (Failed(state)) return WarningInk();
        if (Asking(state))
            return theme == 1 || theme == 4 ? new SolidColorBrush(Color.FromRgb(192, 78, 0)) : Brushes.Orange;
        return Ink(4);
    }
    static FrameworkElement Block(Chat c, Deck deck, int index)
    {
        var grid = new DockPanel { Height = 24, Width = 232,
                                   ToolTip = new TextBlock { Text = c.title + " · " + c.state,
                                                             TextWrapping = TextWrapping.Wrap, MaxWidth = 320 } };
        var status = c.state == "완료" ? Done(deck, c) : Text(c.state, 11, 5, true);
        if (Attention(c.state)) ((TextBlock)status).Foreground = StatusInk(c.state);
        DockPanel.SetDock(status, Dock.Right);
        grid.Children.Add(status);
        if (deck.sourceLabels)
        {
            bool gpt = c.id.StartsWith("chat/") || c.id.StartsWith("app/");
            var tag = Text(gpt ? "ChatGPT" : "Codex", 10, gpt ? 4 : 5, true);
            tag.Margin = new Thickness(0, 0, 7, 0);
            grid.Children.Add(tag);
        }
        var title = Text(c.title, deck.sourceLabels && c.title.Length > 12 ? 11 : 12, 2, true);
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        title.Margin = new Thickness(0, 0, 4, 0);
        grid.Children.Add(title);
        if (deck.ids.Count > 1)
        {
            grid.Cursor = System.Windows.Input.Cursors.Hand;
            grid.Background = Brushes.Transparent;
            grid.MouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true;
                if (deck.Next(true))
                    Draw();
            };
        }
        return grid;
    }
    static void Reveal(Deck deck, Grid viewport, Border surface, FrameworkElement content, SolidColorBrush tint)
    {
        if (deck.entering != deck.current || !SystemParameters.ClientAreaAnimation)
            return;
        double ms = Math.Max(0, (DateTime.UtcNow - deck.arrived).TotalMilliseconds);
        if (ms >= 1100)
            return;
        if (deck.expand && ms < 300)
        {
            var slide = new DoubleAnimation(deck.initialHeight, 45, TimeSpan.FromMilliseconds(300)) {
                BeginTime = TimeSpan.FromMilliseconds(-ms),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                FillBehavior = FillBehavior.HoldEnd
            };
            viewport.Height = deck.initialHeight;
            viewport.BeginAnimation(FrameworkElement.HeightProperty, slide);
        }
        var tr = new TranslateTransform();
        content.RenderTransform = tr;
        Animate(tr, TranslateTransform.YProperty, 15, 0, 540, 0, ms);
        content.Opacity = 0;
        content.BeginAnimation(UIElement.OpacityProperty,
                               new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(440)) {
                                   BeginTime = TimeSpan.FromMilliseconds(-ms),
                                   EasingFunction = new SineEase { EasingMode = EasingMode.EaseOut }
                               });
        double normal = tint.Opacity;
        Animate(tint, Brush.OpacityProperty, normal + .15, normal, 1050, 0, ms);
        if (deck.expand)
            surface.BeginAnimation(
                UIElement.OpacityProperty,
                new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(300)) { BeginTime =
                                                                                TimeSpan.FromMilliseconds(-ms) });
    }
    static void Move(FrameworkElement el, double a, double b, Action done)
    {
        var tr = new TranslateTransform();
        el.RenderTransform = tr;
        var anim = new DoubleAnimation(a, b, TimeSpan.FromMilliseconds(320)) {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
        };
        if (done != null)
            anim.Completed += delegate
            {
                done();
            };
        tr.BeginAnimation(TranslateTransform.XProperty, anim);
    }
    static void Dismiss(StackPanel parent, Deck deck)
    {
        var view = deck.viewport;
        if (view == null)
            return;
        var owner = view.Parent as Panel;
        if (owner != null)
            owner.Children.Remove(view);
        if (!SystemParameters.ClientAreaAnimation || view.Height < .1)
        {
            deck.viewport = null;
            deck.closing = false;
            return;
        }
        parent.Children.Add(view);
        if (deck.closing)
            return;
        deck.closing = true;
        view.IsHitTestVisible = false;
        var surface = (Border)view.Children[0];
        var frame = (Grid)surface.Child;
        var transform = new TranslateTransform();
        frame.RenderTransform = transform;
        transform.BeginAnimation(TranslateTransform.YProperty,
                                 new DoubleAnimation(0, 13, TimeSpan.FromMilliseconds(340)) {
                                     EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
                                 });
        surface.BeginAnimation(UIElement.OpacityProperty,
                               new DoubleAnimation(surface.Opacity, 0, TimeSpan.FromMilliseconds(350)) {
                                   EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
                               });
        double height = view.Height;
        view.BeginAnimation(FrameworkElement.HeightProperty, null);
        view.Height = height;
        var fold = new DoubleAnimation(height, 0, TimeSpan.FromMilliseconds(380)) {
            BeginTime = TimeSpan.FromMilliseconds(120),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
        };
        fold.Completed += delegate
        {
            if (deck.viewport != view || !deck.closing)
                return;
            var host = view.Parent as Panel;
            if (host != null)
                host.Children.Remove(view);
            deck.viewport = null;
            deck.closing = false;
        };
        view.BeginAnimation(FrameworkElement.HeightProperty, fold);
    }
    static void Slot(StackPanel parent, Deck deck, Chat[] list)
    {
        var prior = deck.selected;
        deck.Sync(list);
        Chat prev = deck.outgoing;
        deck.outgoing = null;
        if (deck.selected == null)
        {
            Dismiss(parent, deck);
            return;
        }
        if (prior == null)
            deck.initialHeight = deck.closing && deck.viewport != null ? deck.viewport.Height : 0;
        deck.closing = false;
        if (prior != null && prev == null && !deck.ids.Contains(prior.id) && deck.entering != deck.current)
            prev = prior;

        var frame = new Grid { Width = 232, Height = 24, ClipToBounds = true };
        var next = Block(deck.selected, deck, deck.ids.IndexOf(deck.current));
        frame.Children.Add(next);
        if (prev != null && prev.id != deck.current && SystemParameters.ClientAreaAnimation)
        {
            var old = Block(prev, deck, deck.ids.IndexOf(prev.id));
            frame.Children.Add(old);
            Move(old, 0, -235, () => frame.Children.Remove(old));
            Move(next, 235, 0, null);
        }
        var tint = (SolidColorBrush)Ink(5).Clone();
        tint.Opacity = theme == 1 || theme == 4 ? .065 : .1;
        var surface =
            new Border { Child = frame, Margin = new Thickness(0, 9, 0, 0), CornerRadius = new CornerRadius(10),
                         Background = tint, Padding = new Thickness(10, 6, 10, 6) };
        if (deck.selected.state == "완료" || Attention(deck.selected.state))
        {
            var accent = Asking(deck.selected.state) ? Brushes.DarkOrange : StatusInk(deck.selected.state);
            var highlight = (SolidColorBrush)accent.Clone();
            highlight.Opacity = .18;
            surface.Background = highlight;
            surface.BorderBrush = accent;
            surface.BorderThickness = new Thickness(3, 0, 0, 0);
            surface.Padding = new Thickness(7, 6, 10, 6);
            if (SystemParameters.ClientAreaAnimation)
            {
                // Preserve the pulse phase across redraws and slide changes.
                const int halfCycle = 1400;
                long phase = pulseClock.ElapsedMilliseconds % (2 * halfCycle);
                highlight.BeginAnimation(Brush.OpacityProperty, new DoubleAnimation(.10, .26,
                    TimeSpan.FromMilliseconds(halfCycle)) {
                        AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever,
                        EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
                        BeginTime = TimeSpan.FromMilliseconds(-phase)
                    });
            }
        }
        var viewport = new Grid { Height = 45, ClipToBounds = true };
        deck.viewport = viewport;
        surface.Height = 36;
        surface.VerticalAlignment = VerticalAlignment.Top;
        viewport.Children.Add(surface);
        parent.Children.Add(viewport);
        Reveal(deck, viewport, surface, next, tint);
        if (w != null && prior != null && prior.state != "완료" &&
            deck.selected.state == "완료" && deck.playing == deck.current)
        {
            viewport.Loaded += delegate {
                if (deck.viewport == viewport && viewport.IsVisible)
                    viewport.BringIntoView();
            };
        }
    }
    static bool ShowChat(Chat c)
    {
        return (Running(c) && !c.finalQuestion) || recent ||
               c.last > DateTime.UtcNow.AddSeconds(-Math.Max(
                            35, 12 * chats.Count(x => (Running(x) && !x.finalQuestion) || x.last > DateTime.UtcNow.AddMinutes(-3))));
    }
    static void ConversationRows(StackPanel area, Deck deck, Chat[] list)
    {
        deck.sourceLabels = deck == chatDeck && enabled[0] && watch && chatEnabled;
        if (!listMode)
        {
            deck.rows.Clear();
            Slot(area, deck, list);
            return;
        }
        if (deck.viewport != null || deck.ids.Count > 0)
            deck.Hide();
        var present = new HashSet<string>();
        foreach (var c in list.OrderByDescending(Running))
        {
            if (!present.Add(c.id)) continue;
            Deck row;
            if (!deck.rows.TryGetValue(c.id, out row))
                deck.rows[c.id] = row = new Deck();
            row.sourceLabels = deck.sourceLabels;
            Slot(area, row, new[] { c });
        }
        foreach (var id in deck.rows.Keys.Where(id => !present.Contains(id)).ToArray())
        {
            var row = deck.rows[id];
            Slot(area, row, new Chat[0]);
            if (row.viewport == null) deck.rows.Remove(id);
        }
    }
    static IEnumerable<Chat> MergeConversations(Chat[] codex, Chat[] gpt)
    {
        foreach (var c in codex) yield return c;
        foreach (var c in gpt)
        {
            string key = c.id.StartsWith("chat/") ? c.id.Substring(5) : c.routeId;
            if (key != "")
            {
                if (codex.Any(x => String.Equals(x.id, key, StringComparison.OrdinalIgnoreCase) &&
                    (c.id.StartsWith("chat/") || x.title == c.title))) continue;
            }
            else if (c.id.StartsWith("app/") && !String.IsNullOrWhiteSpace(c.title) &&
                     c.title != "제목 미제공" && !c.title.EndsWith("…") &&
                     gpt.Count(x => x.title == c.title) == 1 &&
                     codex.Count(x => x.title == c.title) == 1)
                continue;
            yield return c;
        }
    }
    static void CombinedSlot(StackPanel area)
    {
        var visible = watch ? chats.Where(ShowChat).ToArray() : new Chat[0];
        var list = MergeConversations(visible, chatEnabled ? general.ToArray() : new Chat[0]);
        if (watch && error != "")
            area.Children.Add(Text(error, 11, 3, false));
        ConversationRows(area, chatDeck, list.ToArray());
    }
    static void AddCard(StackPanel body)
    {
        body.Width = 252;
        var card = new Border { Child = body,
                                Background = Ink(1),
                                BorderBrush = Ink(6),
                                BorderThickness = new Thickness(1),
                                CornerRadius = new CornerRadius(15),
                                Padding = new Thickness(14, 10, 14, 10),
                                Margin = new Thickness(0, 0, 0, 8) };
        card.Effect =
            new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 9, ShadowDepth = 2, Opacity = .23 };
        stack.Children.Add(card);
    }
    static void RenderChats()
    {
        if (!enabled[0]) GeneralCard();
        if (!baze)
        {
            bazeDeck.Hide();
            return;
        }
        var panel = new StackPanel();
        AddCard(panel);
        var head = new Grid();
        head.Children.Add(Text("BAZE", 14, 2, true));
        var info = Text(plans[3].failures > 0 && creditData != null ? "이전 값 · 재시도 중" : "총 잔여 크레딧", 11, 3, false);
        info.HorizontalAlignment = HorizontalAlignment.Right;
        head.Children.Add(info);
        panel.Children.Add(head);
        var line = new Grid { Height = 25, ToolTip = creditTip };
        var value = Text(balance, 17, 4, true);
        if (creditData != null && LowCredits((D)creditData["total"]))
            value.Foreground = WarningInk();
        else if (theme == 1 || theme == 4)
            value.Foreground = Brushes.Black;
        line.Children.Add(value);
        var ts = Text(creditTime == "" ? "" : creditTime + " 확인", 10, 3, false);
        ts.HorizontalAlignment = HorizontalAlignment.Right;
        line.Children.Add(ts);
        panel.Children.Add(line);
        if (creditData == null || bazeUnauthorized)
        {
            var setup = Text("API 키 연결 설정 ↗", 11, 4, true);
            setup.Cursor = System.Windows.Input.Cursors.Hand;
            setup.ToolTip = creditTip;
            setup.MouseLeftButtonDown += (sender, e) => { e.Handled = true; ConfigureBazeCredits(); };
            panel.Children.Add(setup);
        }
        if (creditData != null && !compact)
        {
            CreditRow(panel, "월간 사용량", (D)creditData["monthly_allocated"], 5);
            CreditRow(panel, "내 크레딧 사용량", (D)creditData["org_granted"], 4);
            var extra = (D)creditData["purchased"];
            if (Convert.ToDecimal(extra["quota"]) != 0 || Convert.ToDecimal(extra["used"]) != 0)
                CreditRow(panel, "구매분 사용량", extra, 4);
        }
        ConversationRows(panel, bazeDeck, web.ToArray());
    }
    static readonly System.Diagnostics.Stopwatch pulseClock = System.Diagnostics.Stopwatch.StartNew();
    static void Rotate()
    {
        if (!listMode && (bazeDeck.Next(false) | chatDeck.Next(false) | localDecks[1].Next(false) | localDecks[2].Next(false)))
            Draw();
    }
    static DispatcherTimer slider;
    static void StartSlides()
    {
        slider = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(125) };
        slider.Tick += delegate
        {
            Rotate();
        };
        slider.Start();
    }
}
