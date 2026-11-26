using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using GameRandom.DISystem.DiSystem;
using GameRandom.Scripts.RollGameSystem;
using GameRandom.Scripts.RollGameSystem.Enums;
using GameRandom.Scripts.RollGameSystem.GenerateGames;
using GameRandom.Scripts.Service;
using GameRandom.Scripts.StartupLogic;
using GameRandom.Scripts.SteamSDK.SteamsContexts;
using GameRandom.Scripts.SteamSDK.SteamWebAPI.UrlData;
using GameRandom.Scripts.WindowServices.ErrorServiceSystem;

namespace GameRandom.Scripts.SteamSDK.SteamWebAPI;

public class SteamWebApi : ISteamWebService
{
    private string? ApiKey;

    IUserOwnerGames _ownerGames = new UserOwnedGames();
    IProfileSummary _profileSummary = new UserProfileSummary();
    
    public SteamWebApi()
    {
        if (GameEnvLoad._envCollection.TryGetValue(EnvType.SteamApiEnv, out var value))
        {
            ApiKey = value;
        }
        
        if (string.IsNullOrEmpty(ApiKey))
        {
            throw new ArgumentException("Failed load steam web api. Check ethernet connection");
        }
    }
    
    public async Task<SteamProfile?> GetProfile(ulong steamId64, CancellationToken token = default)
    {
        Logger.Debug($"Try get profile by id: {steamId64}");

        var profileUrlFormat = new ProfileUrlFormat(steamId64);
        
        return await _profileSummary.GetUserData(SteamApiUrlBuilder.BuildUrl(profileUrlFormat),
            steamId64, token);
    }

    public async Task<JsonDocument?> GetOwnedGames(ulong steamId64)
    {
        var ownedGamesUrlFormat = new OwnedGamesUrlFormat(steamId64);
        return await _ownerGames.GetPlayerLibrary(SteamApiUrlBuilder.BuildUrl(ownedGamesUrlFormat));
    }

    public async Task<GenerateGameStruct> GetGameFromStore(int appId)
    {
        return await _ownerGames.GetAppInfoFromAppId(appId);
    }
}

public class UserOwnedGames : IUserOwnerGames
{
    private static readonly HttpClient _client = new();
    private HttpResponseMessage _response = null!;
    private const int MaxHttpGetInter = 3;

    private readonly HashSet<string> _nonGameTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "Photo editing",
        "Utilities",
        "Game development",
        "Animation & Modeling",
        "Illustration"
    };
    
    public async Task<JsonDocument?> GetPlayerLibrary(string steamApiKey)
    {
        try
        {
            var response = await _client.GetAsync(steamApiKey);
            var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());

            var responseProperty = document.RootElement.GetProperty("response");

            if (!responseProperty.TryGetProperty("games", out var value))
            {
                ShowError("Steam profile is private or not game views");
                return null;
            }
            
            return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        }
        catch (Exception e)
        {
            Logger.Error(e.Message);
            return null;
        }
    }

    public async Task<GenerateGameStruct> GetAppInfoFromAppId(int appId)
    {
        try
        {
            string url = CreateSteamStoreUrl(appId);

            if (!await CheckResponseAsync(url))
                return new GenerateGameStruct{StatusCode = GenerationStatusCode.GenerateNext};
            
            var json = await _response.Content.ReadAsStreamAsync();
            var document = await JsonDocument.ParseAsync(json);
            var root = document.RootElement;
            var appIdStr = root.EnumerateObject().First().Name;  
            var appDataElement = root.GetProperty(appIdStr).GetProperty("data");

            return CreateAppSavedContext(appDataElement, appId);
        }
        catch (Exception e)
        {
            Logger.Error($"Failed to get game from steam store {e.Message}");
            return new GenerateGameStruct {StatusCode = GenerationStatusCode.GenerateNext};
        }
    }

    private async Task<bool> CheckResponseAsync(string url)
    {
        for (int i = 0; i < MaxHttpGetInter; i++)
        {
            _response = await _client.GetAsync(url);

            if (_response.IsSuccessStatusCode)
                return true;
        }
        
        var content = await _response.Content.ReadAsStringAsync();
        ShowError($"{_response.StatusCode}");
        Logger.Error($"HTTP: {_response.StatusCode} {_response.ReasonPhrase} : {content}");

        return false;
    }

    private GenerateGameStruct CreateAppSavedContext(JsonElement jsonElement, int appId)
    {
        string name = jsonElement.GetProperty("name").GetString() ?? "";
        string description = jsonElement.GetProperty("short_description").GetString() ?? "";
        string headerImage = jsonElement.GetProperty("header_image").GetString() ?? "";

        int releaseYear = 0;
        if (jsonElement.TryGetProperty("release_date", out var releaseElement))
        {
            var dateStr = releaseElement.GetProperty("date").GetString(); // например "Aug 21, 2012"
            if (!string.IsNullOrEmpty(dateStr))
            {
                // Парсим дату через DateTime
                if (DateTime.TryParse(dateStr, out var dt))
                    releaseYear = dt.Year;
            }
        }
        
        var genres = new HashSet<string>();
        if (jsonElement.TryGetProperty("genres", out var genresArray) && genresArray.ValueKind == JsonValueKind.Array)
        {
            foreach (var g in genresArray.EnumerateArray())
            {
                var descriptionGenre = g.GetProperty("description").GetString();

                if (string.IsNullOrEmpty(descriptionGenre))
                    continue;

                Logger.Debug($"Genre type = {descriptionGenre} && non game types contains {_nonGameTypes.Contains(descriptionGenre)}");
                
                if (_nonGameTypes.Contains(descriptionGenre))
                {
                    Logger.Error("Failed to create AppSavedContext because not correct game type");
                    return new GenerateGameStruct {StatusCode = GenerationStatusCode.GenerateNext};
                }
                
                genres.Add(descriptionGenre);
            }
               
        }

        var categories = new HashSet<string>();
        if (jsonElement.TryGetProperty("categories", out var categoriesArray) && categoriesArray.ValueKind == JsonValueKind.Array)
        {
            foreach (var c in categoriesArray.EnumerateArray())
                categories.Add(c.GetProperty("description").GetString() ?? "");
        }

        return new GenerateGameStruct {StatusCode = GenerationStatusCode.Successes, AppSavedContext = new SteamGameContext
        {
            AppId = appId,
            AppCategories = categories,
            AppDescription = description,
            AppGenres = genres,
            HeaderImage = headerImage,
            GameName = name,
            AppReleaseYear = releaseYear
        }};
    }

    private string CreateSteamStoreUrl(int appId)
    {
        return $"https://store.steampowered.com/api/appdetails?appids={appId}&cc=EN&l=r";
    }

    private void ShowError(string errorCode)
    {
        if (Di.ResolveInstance.TryGetInstance<IErrorService>() is { } errorService)
            errorService.ShowWindow($"Failed to parse your game with code: {errorCode}");
    }
}

public class UserProfileSummary : IProfileSummary
{
    private static readonly HttpClient _client = new();
    
    public async Task<SteamProfile?> GetUserData(string steamUrl, ulong userId, CancellationToken token = default)
    { 
        try
        {
            var json = await _client.GetStringAsync(steamUrl, token);

            if (string.IsNullOrWhiteSpace(json))
            {
                Logger.Error($"Failed to get user data from url {steamUrl}");
                return null;
            }

            var options = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
            };
            
            var steamProfile = JsonSerializer.Deserialize<SteamProfile>(json, options);

            if (steamProfile == null)
            {
                Logger.Error($"Failed parsing json");
                return null;
            }
            
            return steamProfile;
        }
        catch (Exception e)
        {
            Logger.Debug($"Failed to get user data, profile maybe is private. Log: {e.Message}");
            return null;
        }
    }
}