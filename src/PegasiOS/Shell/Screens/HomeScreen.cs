// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Collections.Generic;
using Aura.UI.Components;
using Aura.UI.Layout;
using Aura.UI.Touch;
using PegasiOS.Settings;
using PegasiOS.Shell.Components;

namespace PegasiOS.Shell.Screens;

/// <summary>
/// The first screen: the clock, the date and a tile for each app the phone has, over the
/// wallpaper. The tiles are made again when the phone gets or loses an app. The settings say
/// whether the wallpaper is shown, whether the tiles take the accent, and how the clock counts.
/// </summary>
internal sealed class HomeScreen : Screen
{
    private const int ClockScale = 4;
    private const int ClockTopMargin = 40;
    private const int TilesTopMargin = 56;
    private const int TilesPerRow = 3;

    /// <summary>The frames of the skin the tiles' icons take in turn, one color each.</summary>
    private static readonly string[] s_tileFrames = ["button.tile.1", "button.tile.2", "button.tile.3"];

    /// <summary>The frame of every tile's icon when the tiles take the accent.</summary>
    private const string AccentTileFrame = "button.tile.accent";

    private readonly PhoneSettings _settings;
    private readonly ScaledLabel _clock;
    private readonly Label _date;
    private readonly Container _tiles;

    /// <summary>The tiles' place in the screen's layout, which is told their height: it grows with their rows.</summary>
    private readonly ControlNode _tilesNode;

    /// <summary>The picture, read the first time it is shown: a phone whose settings hide it never reads it.</summary>
    private Wallpaper? _wallpaper;

    private bool _wallpaperRead;
    private bool _wallpaperShown;

    /// <summary>The apps the tiles stand for, to make them again in other colors.</summary>
    private IReadOnlyList<Screen> _apps = [];

    private bool _accentTiles;
    private int _minute = -1;

    public HomeScreen(PhoneShell shell) : base(shell, "Home")
    {
        _settings = shell.Settings;
        _accentTiles = _settings.AccentTiles;
        ShowWallpaper(_settings.Wallpaper);

        _clock = new ScaledLabel("00:00", Palette.Text, ClockScale, 0, 0);
        _date = new Label(string.Empty, Palette.DimText, 0, 0);
        Add(_clock, Alignment.Center, ClockTopMargin);
        Add(_date, Alignment.Center);

        _tiles = new Container(0, 0, ContentWidth, AppTile.TileHeight);
        _tilesNode = new ControlNode(_tiles)
        {
            HorizontalAlignment = Alignment.Stretch,
            Margin = new Thickness(0, TilesTopMargin, 0, 0)
        };
        AddChild(_tiles);
        AddNode(_tilesNode);
        Arrange();
    }

    /// <summary>Makes the tiles, one for each app, in that order: the ones that were there go.</summary>
    public void SetApps(IReadOnlyList<Screen> apps)
    {
        _apps = apps;
        for (int i = 0; i < _tiles.Children.Count; i++)
        {
            _tiles.Children[i].Dispose();
        }

        _tiles.Children.Clear();

        // The rows the tiles take. The layout is told, and so is the container: the layout
        // places nothing while the screen is not the one shown.
        int rows = Math.Max(1, (apps.Count + TilesPerRow - 1) / TilesPerRow);
        _tilesNode.Height = rows * AppTile.TileHeight;
        _tiles.SetSize(ContentWidth, rows * AppTile.TileHeight);

        // Tiles left to right, the first and the last of a row against the margins.
        int gap = (ContentWidth - (AppTile.TileWidth * TilesPerRow)) / (TilesPerRow - 1);
        for (int i = 0; i < apps.Count; i++)
        {
            Screen app = apps[i];
            int x = i % TilesPerRow * (AppTile.TileWidth + gap);
            int y = i / TilesPerRow * AppTile.TileHeight;
            string frame = _accentTiles ? AccentTileFrame : s_tileFrames[i % s_tileFrames.Length];
            _tiles.AddChild(new AppTile(app.Name, frame, x, y)
            {
                Click = () => Shell.Open(app)
            });
        }

        Arrange();
    }

    /// <summary>Takes what the settings say of the screen: the wallpaper, the tiles' colors and the clock.</summary>
    public void ApplySettings()
    {
        ShowWallpaper(_settings.Wallpaper);
        if (_settings.AccentTiles != _accentTiles)
        {
            _accentTiles = _settings.AccentTiles;
            SetApps(_apps);
        }

        // The clock is written again on the next pass, in the way it counts now.
        _minute = -1;
        MarkDirty();
    }

    public override void Tick(DateTime now)
    {
        if (now.Minute == _minute)
        {
            return;
        }

        _minute = now.Minute;
        string time = Clock.Time(now, _settings.Clock24);
        string date = Clock.Date(now);
        if (time.Length != _clock.Text.Length || date != _date.Text)
        {
            // Another width: center them again.
            _clock.Text = time;
            _date.Text = date;
            Arrange();
            return;
        }

        _clock.Text = time;
    }

    /// <summary>The part of the wallpaper under the screen, when it is shown.</summary>
    protected override void DrawBackground()
    {
        if (_wallpaperShown)
        {
            _wallpaper?.DrawUnder(GetBuffer(), AbsoluteX, AbsoluteY);
        }
    }

    /// <summary>Shows the wallpaper, reading it the first time, or the skin's plain background.</summary>
    private void ShowWallpaper(bool shown)
    {
        if (shown && !_wallpaperRead)
        {
            _wallpaperRead = true;
            _wallpaper = Wallpaper.Load(Shell.Width, Shell.Height);
        }

        // The screen starts with the skin's background.
        bool showing = shown && _wallpaper is not null;
        if (showing == _wallpaperShown)
        {
            return;
        }

        // The wallpaper covers the screen: the skin's background would never show under it.
        _wallpaperShown = showing;
        SetNormalFrame(showing ? null : TouchSkin.GetFrame("window.screen"));
        MarkDirty();
    }
}
