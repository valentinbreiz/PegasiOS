// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Collections.Generic;
using Aura.UI.Components;
using Aura.UI.Layout;
using Aura.UI.Touch;
using PegasiOS.Shell.Components;

namespace PegasiOS.Shell.Screens;

/// <summary>
/// The first screen: the clock, the date and a tile for each app the phone has, over the
/// wallpaper. The tiles are made again when the phone gets or loses an app.
/// </summary>
internal sealed class HomeScreen : Screen
{
    private const int ClockScale = 4;
    private const int ClockTopMargin = 40;
    private const int TilesTopMargin = 56;
    private const int TilesPerRow = 3;

    /// <summary>The frames of the skin the tiles' icons take in turn, one color each.</summary>
    private static readonly string[] s_tileFrames = ["button.tile.1", "button.tile.2", "button.tile.3"];

    private readonly Wallpaper? _wallpaper;
    private readonly ScaledLabel _clock;
    private readonly Label _date;
    private readonly Container _tiles;

    /// <summary>The tiles' place in the screen's layout, which is told their height: it grows with their rows.</summary>
    private readonly ControlNode _tilesNode;

    private int _minute = -1;

    public HomeScreen(PhoneShell shell) : base(shell, "Home")
    {
        _wallpaper = Wallpaper.Load(shell.Width, shell.Height);
        if (_wallpaper is not null)
        {
            // The wallpaper covers the screen: the skin's background would never show under it.
            SetNormalFrame(null);
        }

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
            _tiles.AddChild(new AppTile(app.Name, s_tileFrames[i % s_tileFrames.Length], x, y)
            {
                Click = () => Shell.Open(app)
            });
        }

        Arrange();
    }

    public override void Tick(DateTime now)
    {
        if (now.Minute == _minute)
        {
            return;
        }

        _minute = now.Minute;
        _clock.Text = Clock.Time(now);

        string date = Clock.Date(now);
        if (date != _date.Text)
        {
            // Another day is another width: center it again.
            _date.Text = date;
            Arrange();
        }
    }

    /// <summary>The part of the wallpaper under the screen, when the kernel could read the picture.</summary>
    protected override void DrawBackground()
    {
        _wallpaper?.DrawUnder(GetBuffer(), AbsoluteX, AbsoluteY);
    }
}
