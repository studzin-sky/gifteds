using Gifteds.Core.Camera;
using Gifteds.Core.Common;
using Gifteds.Core.Entities;
using Gifteds.Core.Input;
using Gifteds.Core.Rendering;
using Gifteds.Core.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Gifteds.Core;

public sealed class GiftedsGame : Game
{
    private readonly GraphicsDeviceManager _graphics;
    private readonly List<Vector2> _heroPositions = new(4);

    private SpriteBatch _spriteBatch = null!;
    private RenderTarget2D _virtualTarget = null!;
    private MonoGameInputProvider _input = null!;
    private TileMap _map = null!;
    private GameSession _session = null!;
    private CoopCamera _camera = null!;
    private GameRenderer _renderer = null!;

    private float _accumulator;
    private bool _isPaused;

    public GiftedsGame()
    {
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = GameConstants.VirtualWidth * 3,
            PreferredBackBufferHeight = GameConstants.VirtualHeight * 3
        };

        Content.RootDirectory = "Content";
        IsMouseVisible = true;
        Window.AllowUserResizing = true;
        Window.Title = "GIFTEDS - Valparaiso Vertical Slice";
    }

    protected override void Initialize()
    {
        base.Initialize();

        _input = new MonoGameInputProvider();

        string mapPath = Path.Combine(AppContext.BaseDirectory, "Content", "Maps", "valparaiso_arena.ldtk");
        _map = File.Exists(mapPath)
            ? LdtkLoader.LoadFromFile(mapPath)
            : TileMap.CreateFallbackArena();

        int initialPlayers = Math.Max(2, _input.ActivePlayerCount);
        _session = new GameSession(_map, initialPlayers);
        _camera = new CoopCamera();

        Vector2 initialFocus = _session.Heroes.Count > 0
            ? _session.Heroes[0].Center
            : new Vector2(_map.WorldWidth * 0.5f, _map.WorldHeight * 0.5f);

        _camera.SnapTo(
            initialFocus,
            _map.WorldWidth,
            _map.WorldHeight,
            GameConstants.VirtualWidth,
            GameConstants.VirtualHeight);
    }

    protected override void LoadContent()
    {
        _spriteBatch = new SpriteBatch(GraphicsDevice);
        _virtualTarget = new RenderTarget2D(
            GraphicsDevice,
            GameConstants.VirtualWidth,
            GameConstants.VirtualHeight);
        _renderer = new GameRenderer(GraphicsDevice);
    }

    protected override void Update(GameTime gameTime)
    {
        _input.Update();

        if (_input.GetState(0).PausePressed)
        {
            _isPaused = !_isPaused;
        }

        if (!_isPaused)
        {
            float frameDt = MathF.Min((float)gameTime.ElapsedGameTime.TotalSeconds, 0.1f);
            _accumulator += frameDt;

            while (_accumulator >= GameConstants.FixedDeltaTime)
            {
                StepSimulation(GameConstants.FixedDeltaTime);
                _accumulator -= GameConstants.FixedDeltaTime;
            }
        }

        base.Update(gameTime);
    }

    private void StepSimulation(float dt)
    {
        _session.Update(_input, dt);

        float shake = _session.ConsumeCameraShake();
        if (shake > 0f)
        {
            _camera.AddShake(shake);
        }

        _renderer.Update(_session, _camera, dt);

        _heroPositions.Clear();
        foreach (HeroEntity hero in _session.Heroes)
        {
            if (!hero.IsDowned || _session.Heroes.Count == 1)
            {
                _heroPositions.Add(hero.Center);
            }
        }

        if (_heroPositions.Count == 0 && _session.Heroes.Count > 0)
        {
            _heroPositions.Add(_session.Heroes[0].Center);
        }

        _camera.Update(
            _heroPositions,
            _map.WorldWidth,
            _map.WorldHeight,
            dt,
            GameConstants.VirtualWidth,
            GameConstants.VirtualHeight);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.SetRenderTarget(_virtualTarget);
        GraphicsDevice.Clear(Color.Black);
        _renderer.Draw(_spriteBatch, _session, _camera);

        GraphicsDevice.SetRenderTarget(null);
        GraphicsDevice.Clear(Color.Black);

        Rectangle dest = ComputeLetterboxDestination(
            GraphicsDevice.Viewport.Width,
            GraphicsDevice.Viewport.Height,
            GameConstants.VirtualWidth,
            GameConstants.VirtualHeight);

        _spriteBatch.Begin(samplerState: SamplerState.PointClamp);
        _spriteBatch.Draw(_virtualTarget, dest, Color.White);
        _spriteBatch.End();

        base.Draw(gameTime);
    }

    protected override void UnloadContent()
    {
        _renderer?.Dispose();
        _virtualTarget?.Dispose();
        _spriteBatch?.Dispose();
        base.UnloadContent();
    }

    private static Rectangle ComputeLetterboxDestination(
        int viewportWidth,
        int viewportHeight,
        int virtualWidth,
        int virtualHeight)
    {
        if (viewportWidth <= 0 || viewportHeight <= 0)
        {
            return new Rectangle(0, 0, virtualWidth, virtualHeight);
        }

        float scaleX = (float)viewportWidth / virtualWidth;
        float scaleY = (float)viewportHeight / virtualHeight;
        float scale = MathF.Min(scaleX, scaleY);

        int drawWidth = Math.Max(1, (int)MathF.Round(virtualWidth * scale));
        int drawHeight = Math.Max(1, (int)MathF.Round(virtualHeight * scale));
        int offsetX = (viewportWidth - drawWidth) / 2;
        int offsetY = (viewportHeight - drawHeight) / 2;

        return new Rectangle(offsetX, offsetY, drawWidth, drawHeight);
    }
}
