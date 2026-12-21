using Gifteds.Core.Camera;
using Gifteds.Core.Common;
using Microsoft.Xna.Framework;
using Xunit;

namespace Gifteds.Tests;

public sealed class CoopCameraTests
{
    [Fact]
    public void VirtualResolution_Is960x540_AndDefaultZoomPreserves480x270WorldFov()
    {
        Assert.Equal(960, GameConstants.VirtualWidth);
        Assert.Equal(540, GameConstants.VirtualHeight);

        var camera = new CoopCamera();
        Assert.Equal(2.0f, camera.Zoom);

        RectF visible = camera.GetVisibleBounds();
        Assert.Equal(480f, visible.Width, precision: 3);
        Assert.Equal(270f, visible.Height, precision: 3);
    }

    [Fact]
    public void SinglePlayerUpdate_KeepsExactBaseZoom_AndSnapsViewMatrixTranslation()
    {
        var camera = new CoopCamera();
        Vector2[] players = [new Vector2(312.37f, 184.63f)];

        for (int i = 0; i < 60; i++)
        {
            camera.Update(players, worldWidth: 1600, worldHeight: 800, dt: 1f / 60f);
        }

        Assert.Equal(CoopCamera.BaseZoom, camera.Zoom, precision: 4);

        Matrix view = camera.GetViewMatrix();
        Assert.Equal(MathF.Round(view.M41), view.M41);
        Assert.Equal(MathF.Round(view.M42), view.M42);
    }

    [Fact]
    public void CoopUpdate_ClampsZoomWithinMinAndMaxBounds()
    {
        var camera = new CoopCamera();
        Vector2[] farPlayers = [new Vector2(100f, 200f), new Vector2(1400f, 200f)];

        for (int i = 0; i < 120; i++)
        {
            camera.Update(farPlayers, worldWidth: 1600, worldHeight: 800, dt: 1f / 60f);
        }

        Assert.InRange(camera.Zoom, CoopCamera.MinZoom, CoopCamera.MaxZoom);
        Assert.Equal(CoopCamera.MinZoom, camera.Zoom, precision: 2);
    }
}
