namespace GameRandom.Scripts.RollGameSystem.GenerateGames;

public class AppInfo (SteamGameContext savedContext, byte[] imageBytes)
{
    public byte[] ImageBytes { get; } = imageBytes;
    public SteamGameContext AppData { get; } = savedContext;
}