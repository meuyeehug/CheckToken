using System;
using System.Collections.Generic;
using System.Media;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

partial class Meter
{
    static bool notifyBaze = true;
    static readonly List<Window> notices = new List<Window>();
    static MediaPlayer noticeAudio;

    static void PlayNotice()
    {
        try
        {
            if (noticeAudio == null)
            {
                var media = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Media");
                var file = Path.Combine(media, "Windows Notify Messaging.wav");
                if (!File.Exists(file)) file = Path.Combine(media, "notify.wav");
                noticeAudio = new MediaPlayer { Volume = 1 };
                noticeAudio.MediaFailed += delegate {
                    noticeAudio = null;
                    SystemSounds.Exclamation.Play();
                };
                noticeAudio.Open(new Uri(file));
            }
            noticeAudio.Position = TimeSpan.Zero;
            noticeAudio.Play();
        }
        catch (Exception) { SystemSounds.Exclamation.Play(); }
    }

    static void PositionNotices()
    {
        var area = SystemParameters.WorkArea;
        double bottom = area.Bottom - 16;
        foreach (var notice in notices)
        {
            notice.Left = area.Right - notice.Width - 16;
            notice.Top = bottom - notice.Height;
            bottom = notice.Top - 8;
        }
    }

    [DllImport("user32.dll")]
    static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetWindowText(IntPtr window, StringBuilder title, int capacity);
    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr window, out int pid);

    static bool ViewingChat(string service, Chat chat, string app, string caption, int foreground)
    {
        if (chat.hiddenTab || foreground == 0) return false;
        if (chat.tabFocused.HasValue) return chat.tabFocused.Value;
        if (chat.browserWindow != 0) return chat.browserWindow == foreground;
        bool matches = chat.title.Length > 0 && caption.IndexOf(chat.title, StringComparison.OrdinalIgnoreCase) >= 0;
        if (service == "BAZE" || service == "ChatGPT")
        {
            if (!Regex.IsMatch(app, "^(chrome|msedge|whale|brave|firefox|vivaldi|opera|arc)$")) return false;
            return matches || Regex.IsMatch(caption, @"(?i)^" + service + @"\s*[-|]") ||
                (service == "BAZE" && caption.StartsWith("베이즈"));
        }
        string agent = service == "Codex" ? "codex" : service == "Claude Code" ? "claude" : "antigravity";
        if (app == agent) return matches || caption.Equals(agent, StringComparison.OrdinalIgnoreCase) ||
            caption.StartsWith(agent + " ", StringComparison.OrdinalIgnoreCase) || agent == "antigravity";
        if (!Regex.IsMatch(app, "^(windowsterminal|powershell|pwsh|cmd|conhost|code|cursor|wezterm-gui|mintty|alacritty|agy)$"))
            return false;
        return matches || caption.IndexOf(agent, StringComparison.OrdinalIgnoreCase) >= 0 ||
            (agent == "antigravity" && Regex.IsMatch(caption, @"(?i)\b(agy|gemini)\b"));
    }

    static bool ViewingChat(string service, Chat chat)
    {
        var handle = GetForegroundWindow();
        if (handle == IntPtr.Zero || chat.hiddenTab) return false;
        if (chat.browserWindow != 0) return chat.browserWindow == handle.ToInt32();
        var caption = new StringBuilder(512);
        GetWindowText(handle, caption, caption.Capacity);
        int pid;
        GetWindowThreadProcessId(handle, out pid);
        try
        {
            using (var process = System.Diagnostics.Process.GetProcessById(pid))
                return ViewingChat(service, chat, process.ProcessName.ToLowerInvariant(), caption.ToString(), handle.ToInt32());
        }
        catch (ArgumentException) { return false; }
        catch (InvalidOperationException) { return false; }
        catch (System.ComponentModel.Win32Exception) { return false; }
    }

    static bool FinishedTurn(Chat old, Chat current)
    {
        if (old == null || current.state != "완료" || current.last < old.last) return false;
        if (old.state == "작업 중" || old.state == "응답 대기") return true;
        if (old.state == "완료" && old.turn == current.turn) return false;
        return current.turn != "" && old.turn != current.turn && current.last > old.last;
    }

    static void AlertLocal(int provider, List<Chat> before, List<Chat> rows)
    {
        if (!notifyBaze) return;
        var previous = new Dictionary<string, Chat>();
        foreach (var old in before) previous[old.id] = old;
        foreach (var chat in rows)
        {
            Chat old;
            if (previous.TryGetValue(chat.id, out old) && FinishedTurn(old, chat))
                NotifyChat(names[provider], chat);
        }
    }

    static void NotifyChat(string service, Chat chat)
    {
        if (!notifyBaze || w == null || !w.IsVisible || w.Dispatcher.HasShutdownStarted) return;
        if (chat.id != "" && ViewingChat(service, chat))
        {
            PlayNotice();
            return;
        }
        var panel = new StackPanel();
        var header = new DockPanel();
        var time = Text(DateTime.Now.ToString("HH:mm"), 12, 3, false);
        DockPanel.SetDock(time, Dock.Right);
        header.Children.Add(time);
        header.Children.Add(Text("CheckToken  ·  " + service, 13, 3, true));
        panel.Children.Add(header);
        var row = new DockPanel();
        var badge = CompletionBadge(true, 0);
        badge.LayoutTransform = new ScaleTransform(1.14, 1.14);
        badge.Margin = new Thickness(10, 0, 0, 0);
        DockPanel.SetDock(badge, Dock.Right);
        row.Children.Add(badge);
        var title = Text(String.IsNullOrWhiteSpace(chat.title) ? service + " 대화" : chat.title, 15, 2, true);
        title.TextWrapping = TextWrapping.Wrap;
        title.LineHeight = 20;
        title.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
        title.MaxHeight = 40;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        title.ToolTip = chat.title;
        row.Children.Add(title);
        var tint = Ink(4).Clone();
        tint.Opacity = .11;
        panel.Children.Add(new Border {
            Height = 56, CornerRadius = new CornerRadius(11), Background = tint,
            Margin = new Thickness(0, 9, 0, 0), Padding = new Thickness(11, 0, 12, 0),
            BorderBrush = Ink(4), BorderThickness = new Thickness(3, 0, 0, 0), Child = row
        });
        var slide = new TranslateTransform();
        var notice = new Window {
            Owner = w, Width = Math.Min(364, SystemParameters.WorkArea.Width - 32),
            Height = 112, WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize, AllowsTransparency = true, Background = Brushes.Transparent,
            ShowActivated = false, ShowInTaskbar = false, Topmost = true, Focusable = false,
            FontFamily = w.FontFamily, Content = new Border {
                RenderTransform = slide, CornerRadius = new CornerRadius(14), Padding = new Thickness(13, 13, 13, 10),
                Background = Ink(1), BorderBrush = Ink(6), BorderThickness = new Thickness(1), Child = panel
            }
        };
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        bool leaving = false;
        Action dismiss = delegate {
            if (leaving) return;
            leaving = true;
            timer.Stop();
            if (!SystemParameters.ClientAreaAnimation) { notice.Close(); return; }
            var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(180));
            fade.Completed += delegate { if (notice.IsVisible) notice.Close(); };
            slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(14, fade.Duration));
            notice.BeginAnimation(UIElement.OpacityProperty, fade);
        };
        timer.Tick += delegate { dismiss(); };
        notice.MouseLeftButtonDown += delegate { dismiss(); };
        notice.Closed += delegate {
            timer.Stop();
            notices.Remove(notice);
            PositionNotices();
        };
        if (notices.Count >= 3) notices[0].Close();
        notices.Add(notice);
        PositionNotices();
        if (SystemParameters.ClientAreaAnimation)
        {
            var rise = new DoubleAnimation(24, 0, TimeSpan.FromMilliseconds(300)) {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            slide.BeginAnimation(TranslateTransform.YProperty, rise);
            notice.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
        }
        notice.Show();
        timer.Start();
        PlayNotice();
    }
}
