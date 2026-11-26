namespace GameRandom.Scripts.SteamSDK.SteamWebAPI.UrlData;

public abstract class UrlFormats(ulong steamId, float timeout)
{
    public ulong SteamId = steamId;
    public float Timeout = timeout;

    public abstract SteamWebInterfaces SteamWebInterfaces { get;}
}

public class ProfileUrlFormat(ulong steamId, float timeout = 10f) 
    : UrlFormats(steamId, timeout)
{
    public override SteamWebInterfaces SteamWebInterfaces => SteamWebInterfaces.GetPlayerSummaries;
}

public class OwnedGamesUrlFormat(ulong steamId, float timeout = 15f) 
    : UrlFormats(steamId, timeout)
{
    public override SteamWebInterfaces SteamWebInterfaces => SteamWebInterfaces.GetPlayerSummaries;
}