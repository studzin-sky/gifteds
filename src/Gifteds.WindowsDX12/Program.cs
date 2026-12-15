namespace Gifteds.WindowsDX12;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var game = new Gifteds.Core.GiftedsGame();
        game.Run();
    }
}
