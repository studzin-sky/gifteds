using Gifteds.Core.Camera;
using Gifteds.Core.Common;
using Gifteds.Core.Entities;
using Gifteds.Core.Input;
using Gifteds.Core.Rendering;
using Gifteds.Core.World;
using Gifteds.Core.World.Generation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Gifteds.Core;

public enum GameScreen
{
    MainMenu,
    HeroSelect,
    Settings,
    Playing,
    Paused
}

public sealed class GiftedsGame : Game
{
    private const int MainMenuItemCount = 3; // START GAME, PRACTICE, SETTINGS
    private const int PauseMenuItemCount = 2; // RESUME, MAIN MENU
    private const int HeroGridSlots = 5; // 0: Kael, 1: Volt, 2: Magma, 3: Locked (Erda), 4: Locked (Vind)
    private static readonly HeroId?[] RosterSlots = [HeroId.Kael, HeroId.Volt, HeroId.Magma, null, null];

    private readonly GraphicsDeviceManager _graphics;
    private readonly List<Vector2> _heroPositions = new(4);
    private readonly BiomeGenerator _biomeGenerator = new();

    private SpriteBatch _spriteBatch = null!;
    private RenderTarget2D _virtualTarget = null!;
    private MonoGameInputProvider _input = null!;
    private TileMap _map = null!;
    private GameSession? _session;
    private CoopCamera _camera = null!;
    private GameRenderer _renderer = null!;
    private BiomeRuleset? _valparaisoRuleset;
    private IReadOnlyList<RoomTemplate>? _valparaisoRoomPool;
    private int _currentSeed;

    private KeyboardState _prevMenuKeyboard;
    private GamePadState _prevMenuGamePad;
    private float _accumulator;
    private GameScreen _screen = GameScreen.MainMenu;
    private int _menuIndex;
    private int _heroIndex;
    private HeroId _selectedHero = HeroId.Kael;
    private bool _pendingPractice;
    private int _pauseIndex;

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
        Window.Title = "GIFTEDS - Nordic-Industrial Roguelike";
    }

    protected override void Initialize()
    {
        base.Initialize();

        _input = new MonoGameInputProvider();
        _camera = new CoopCamera();
        _prevMenuKeyboard = Keyboard.GetState();
        _prevMenuGamePad = GamePad.GetState(PlayerIndex.One);
        _screen = GameScreen.MainMenu;
        _menuIndex = 0;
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

    private void StartRun(bool isPractice, HeroId selectedHero, int? seedOverride = null)
    {
        _selectedHero = selectedHero;
        if (isPractice)
        {
            _currentSeed = 0;
            _map = TileMap.CreatePracticeArena();
            _session = new GameSession(_map, initialPlayerCount: 1, isPractice: true, primaryHero: selectedHero);
        }
        else
        {
            _currentSeed = seedOverride ?? Random.Shared.Next(1, 1_000_000);
            _map = GenerateValparaisoMap(_currentSeed);

            // Start with 1 player (selected hero) by default; additional players join when extra pads or F2 P2 are active
            int initialPlayers = Math.Max(1, _input.ActivePlayerCount);
            _session = new GameSession(_map, initialPlayerCount: initialPlayers, isPractice: false, primaryHero: selectedHero);
        }

        Vector2 initialFocus = _session.Heroes.Count > 0
            ? _session.Heroes[0].Center
            : new Vector2(_map.WorldWidth * 0.5f, _map.WorldHeight * 0.5f);

        _camera.SnapTo(
            initialFocus,
            _map.WorldWidth,
            _map.WorldHeight,
            GameConstants.VirtualWidth,
            GameConstants.VirtualHeight);

        _accumulator = 0f;
        _pauseIndex = 0;
        _screen = GameScreen.Playing;
    }

    private TileMap GenerateValparaisoMap(int seed)
    {
        try
        {
            string rulesetPath = Path.Combine(AppContext.BaseDirectory, "Content", "Biomes", "valparaiso.ruleset.json");
            _valparaisoRuleset ??= BiomeRuleset.LoadFromFile(rulesetPath);

            if (_valparaisoRoomPool is null)
            {
                string biomeMapPath = Path.Combine(
                    AppContext.BaseDirectory,
                    _valparaisoRuleset.LdtkMapPath.Replace('/', Path.DirectorySeparatorChar));

                if (!File.Exists(biomeMapPath))
                {
                    biomeMapPath = Path.Combine(AppContext.BaseDirectory, "Content", "Maps", "valparaiso_biome.ldtk");
                }

                if (File.Exists(biomeMapPath))
                {
                    _valparaisoRoomPool = LdtkLoader.LoadRoomPoolFromFile(biomeMapPath);
                }
            }

            if (_valparaisoRoomPool is { Count: > 0 })
            {
                GeneratedBiome generated = _biomeGenerator.Generate(_valparaisoRuleset, _valparaisoRoomPool, seed);
                return generated.Map;
            }
        }
        catch
        {
            // Fall through gracefully to static LDtk arena or built-in fallback arena.
        }

        string arenaPath = Path.Combine(AppContext.BaseDirectory, "Content", "Maps", "valparaiso_arena.ldtk");
        return File.Exists(arenaPath)
            ? LdtkLoader.LoadFromFile(arenaPath)
            : TileMap.CreateFallbackArena();
    }

    protected override void Update(GameTime gameTime)
    {
        float frameDt = MathF.Min((float)gameTime.ElapsedGameTime.TotalSeconds, 0.1f);
        _input.Update();

        KeyboardState kb = Keyboard.GetState();
        GamePadState gp = GamePad.GetState(PlayerIndex.One);

        bool upPressed = IsKeyPressed(kb, Keys.W) || IsKeyPressed(kb, Keys.Up)
            || IsPadPressed(gp, Buttons.DPadUp)
            || (gp.ThumbSticks.Left.Y > 0.5f && _prevMenuGamePad.ThumbSticks.Left.Y <= 0.5f);

        bool downPressed = IsKeyPressed(kb, Keys.S) || IsKeyPressed(kb, Keys.Down)
            || IsPadPressed(gp, Buttons.DPadDown)
            || (gp.ThumbSticks.Left.Y < -0.5f && _prevMenuGamePad.ThumbSticks.Left.Y >= -0.5f);

        bool leftPressed = IsKeyPressed(kb, Keys.A) || IsKeyPressed(kb, Keys.Left)
            || IsPadPressed(gp, Buttons.DPadLeft)
            || (gp.ThumbSticks.Left.X < -0.5f && _prevMenuGamePad.ThumbSticks.Left.X >= -0.5f);

        bool rightPressed = IsKeyPressed(kb, Keys.D) || IsKeyPressed(kb, Keys.Right)
            || IsPadPressed(gp, Buttons.DPadRight)
            || (gp.ThumbSticks.Left.X > 0.5f && _prevMenuGamePad.ThumbSticks.Left.X <= 0.5f);

        bool confirmPressed = IsKeyPressed(kb, Keys.Enter) || IsKeyPressed(kb, Keys.Space) || IsKeyPressed(kb, Keys.J)
            || IsPadPressed(gp, Buttons.A) || IsPadPressed(gp, Buttons.Start);

        bool backPressed = IsKeyPressed(kb, Keys.Escape) || IsKeyPressed(kb, Keys.Back)
            || IsPadPressed(gp, Buttons.B);

        switch (_screen)
        {
            case GameScreen.MainMenu:
                _renderer.UpdateMenu(frameDt);
                if (upPressed)
                {
                    _menuIndex = (_menuIndex - 1 + MainMenuItemCount) % MainMenuItemCount;
                }
                else if (downPressed)
                {
                    _menuIndex = (_menuIndex + 1) % MainMenuItemCount;
                }
                else if (confirmPressed)
                {
                    switch (_menuIndex)
                    {
                        case 0:
                            _pendingPractice = false;
                            _screen = GameScreen.HeroSelect;
                            break;
                        case 1:
                            _pendingPractice = true;
                            _screen = GameScreen.HeroSelect;
                            break;
                        case 2:
                            _screen = GameScreen.Settings;
                            break;
                    }
                }
                break;

            case GameScreen.HeroSelect:
                _renderer.UpdateMenu(frameDt);
                if (leftPressed)
                {
                    _heroIndex = (_heroIndex - 1 + HeroGridSlots) % HeroGridSlots;
                }
                else if (rightPressed)
                {
                    _heroIndex = (_heroIndex + 1) % HeroGridSlots;
                }
                else if (upPressed || downPressed)
                {
                    int col = _heroIndex % 3;
                    int row = _heroIndex / 3;
                    int nextRow = 1 - row;
                    int candidate = nextRow * 3 + col;
                    _heroIndex = candidate < HeroGridSlots ? candidate : HeroGridSlots - 1;
                }
                else if (backPressed)
                {
                    _screen = GameScreen.MainMenu;
                }
                else if (confirmPressed && RosterSlots[_heroIndex] is HeroId chosenHero)
                {
                    StartRun(_pendingPractice, chosenHero);
                }
                break;

            case GameScreen.Settings:
                _renderer.UpdateMenu(frameDt);
                if (backPressed || confirmPressed)
                {
                    _screen = GameScreen.MainMenu;
                }
                break;

            case GameScreen.Playing:
                if (_input.GetState(0).PausePressed)
                {
                    _pauseIndex = 0;
                    _screen = GameScreen.Paused;
                }
                else if (IsKeyPressed(kb, Keys.F5) && _session is { IsPractice: false })
                {
                    StartRun(isPractice: false, _selectedHero);
                }
                else
                {
                    _accumulator += frameDt;
                    while (_accumulator >= GameConstants.FixedDeltaTime)
                    {
                        StepSimulation(GameConstants.FixedDeltaTime);
                        _accumulator -= GameConstants.FixedDeltaTime;
                    }
                }
                break;

            case GameScreen.Paused:
                if (upPressed || downPressed)
                {
                    _pauseIndex = (_pauseIndex + 1) % PauseMenuItemCount;
                }
                else if (backPressed)
                {
                    _screen = GameScreen.Playing;
                }
                else if (confirmPressed)
                {
                    if (_pauseIndex == 0)
                    {
                        _screen = GameScreen.Playing;
                    }
                    else
                    {
                        _screen = GameScreen.MainMenu;
                        _session = null;
                    }
                }
                break;
        }

        _prevMenuKeyboard = kb;
        _prevMenuGamePad = gp;
        base.Update(gameTime);
    }

    private bool IsKeyPressed(KeyboardState current, Keys key) =>
        current.IsKeyDown(key) && !_prevMenuKeyboard.IsKeyDown(key);

    private bool IsPadPressed(GamePadState current, Buttons button) =>
        current.IsConnected && current.IsButtonDown(button) && !_prevMenuGamePad.IsButtonDown(button);

    private void StepSimulation(float dt)
    {
        if (_session is null)
        {
            return;
        }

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

        switch (_screen)
        {
            case GameScreen.MainMenu:
                _renderer.DrawMainMenu(_spriteBatch, _menuIndex, showSettings: false);
                break;

            case GameScreen.HeroSelect:
                _renderer.DrawHeroSelect(_spriteBatch, _heroIndex, _pendingPractice, p2Active: _input.ActivePlayerCount >= 2);
                break;

            case GameScreen.Settings:
                _renderer.DrawMainMenu(_spriteBatch, _menuIndex, showSettings: true);
                break;

            case GameScreen.Playing:
                if (_session is not null)
                {
                    _renderer.Draw(_spriteBatch, _session, _camera);
                }
                break;

            case GameScreen.Paused:
                if (_session is not null)
                {
                    _renderer.Draw(_spriteBatch, _session, _camera);
                    _renderer.DrawPauseOverlay(_spriteBatch, _pauseIndex);
                }
                break;
        }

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
