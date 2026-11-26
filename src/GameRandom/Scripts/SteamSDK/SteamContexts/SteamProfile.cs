using System.Text.Json.Serialization;

namespace GameRandom.Scripts.SteamSDK.SteamsContexts;

public class SteamProfile
{
    public ulong memberID;
    public string nickname;
    public string avatar32x32;
    public string avatar64x64;
    public string avatar184x184;
}