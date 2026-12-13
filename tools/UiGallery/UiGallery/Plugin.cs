using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Command;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using XivHubPluginKit.UI;

namespace UiGallery;

/// <summary>Hosts <see cref="Hub.Gallery"/> and <see cref="Hub.ThemeEditor"/> in a window opened with /hubui.</summary>
public sealed class Plugin : IDalamudPlugin
{
    private const string Command = "/hubui";

    private readonly IDalamudPluginInterface _pi;
    private readonly ICommandManager _commands;
    private readonly WindowSystem _windows = new("XivHubUiGallery");
    private readonly GalleryWindow _window = new();

    public Plugin(IDalamudPluginInterface pi, ICommandManager commands, IPluginLog log)
    {
        _pi = pi;
        _commands = commands;
        Hub.Init(pi.UiBuilder, pi.GetPluginConfigDirectory(), (msg, ex) => log.Warning(ex, msg));

        _windows.AddWindow(_window);
        _pi.UiBuilder.Draw += Draw;
        _pi.UiBuilder.OpenMainUi += Toggle;
        _commands.AddHandler(Command, new CommandInfo((_, _) => Toggle()) { HelpMessage = "Open the XivHub UI gallery." });
    }

    private void Toggle() => _window.Toggle();

    private void Draw()
    {
        Hub.Theme.Push();
        try { _windows.Draw(); }
        finally { Hub.Theme.Pop(); }
    }

    public void Dispose()
    {
        _commands.RemoveHandler(Command);
        _pi.UiBuilder.Draw -= Draw;
        _pi.UiBuilder.OpenMainUi -= Toggle;
        _windows.RemoveAllWindows();
        Hub.Dispose();
    }

    private sealed class GalleryWindow : Window
    {
        private int _page;

        private static readonly Hub.NavItem[] Pages =
        [
            new(FontAwesomeIcon.Th, "Components"),
            new(FontAwesomeIcon.Palette, "Theme"),
        ];

        public GalleryWindow() : base("XivHub UI Gallery###xivhubuigallery")
        {
            SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(420, 360), MaximumSize = new Vector2(4000, 4000) };
            Size = new Vector2(1000, 760);
            SizeCondition = ImGuiCond.FirstUseEver;
        }

        public override void Draw()
        {
            Hub.Theme.FocusGlow();
            using (Hub.Shell("gallery", new Hub.Brand("UI Gallery", "v0.1.0"), Pages, ref _page))
            {
                if (_page == 0)
                    Hub.Gallery();
                else
                {
                    Hub.PageHeader("Theme", "Settings shared by every XivHub plugin.");
                    Hub.ThemeEditor();
                }
            }
        }
    }
}
