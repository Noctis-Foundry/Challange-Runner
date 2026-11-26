using System;
using System.Collections.Generic;
using System.Web;
using GameRandom.Scripts.SteamSDK.SteamWebAPI.UrlData;

namespace GameRandom.Scripts.SteamSDK.SteamWebAPI;

public static class SteamApiUrlBuilder
{
    private static readonly Dictionary<SteamWebInterfaces, string> UrlEndpoints //TODO load from json file
        = new()
        {
            [SteamWebInterfaces.GetPlayerSummaries] = "https://api.arocka.site/steam/api/profile/",
        };
    
    public static string BuildUrl(UrlFormats format)
    {
        if (!UrlEndpoints.TryGetValue(format.SteamWebInterfaces, out var baseUrl))
            throw new KeyNotFoundException($"Not Found endpoints {format.SteamWebInterfaces}");
        
        baseUrl = baseUrl.TrimEnd('/');
        var query = HttpUtility.ParseQueryString(string.Empty);
        
        string fullPath = format switch
        {
            ProfileUrlFormat profile => BuildProfilePath(baseUrl, profile, query),
            
            // OwnedGamesUrlFormat games => BuildOwnedGamesPath(baseUrl, games, query),

            _ => throw new NotSupportedException($"Unknown type {format.GetType().Name}")
        };

        var queryString = query.ToString();
        return string.IsNullOrEmpty(queryString) ? fullPath : $"{fullPath}?{queryString}";
    }

    private static string BuildProfilePath(string baseUrl, ProfileUrlFormat data, System.Collections.Specialized.NameValueCollection query)
    {
        query["steamid"] = data.SteamId.ToString();
        return $"{baseUrl}/";
    }

    private static string BuildOwnedGamesPath(string baseUrl, OwnedGamesUrlFormat data, System.Collections.Specialized.NameValueCollection query)
    {
        query["steamid"] = data.SteamId.ToString();
        return $"{baseUrl}/";
    }
}