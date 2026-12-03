using Dfo.Server.HttpApi;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dfo.Server.Application.Administration;
using Dfo.Server.Data.Administration;
using Dfo.Server.Data.Events;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;
namespace Dfo.Server.GmWeb;
internal static class GmJoustEndpoints
{
    private const string Prefix = "/api/gm/v1/events/joust";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };
    internal static void Map(RouteGroupBuilder group)
    {
        var permission = new GmRequiredPermission(GmPermission.All);
        Map("GET", "/settings", HttpRouteOperation.JoustSettings, (HttpContext c) => new QueryGmJoustSettingsCommand(Secret(c)));
        Map("GET", "/current-round", HttpRouteOperation.JoustRound, (HttpContext c) => new QueryGmJoustCurrentRoundCommand(Secret(c)));
        Map("POST", "/current-round/champion", HttpRouteOperation.JoustChampion, async (HttpContext c) => new ChangeGmJoustChampionCommand(Secret(c), await Read<JoustChampionChange>(c, "场次")));
        Map("POST", "/settings", HttpRouteOperation.JoustChange, async (HttpContext c) => new ChangeGmJoustSettingsCommand(Secret(c), await Read<JoustSettingsChange>(c, "活动")));
        void Map(string method, string path, HttpRouteOperation operation, Delegate parser) =>
            GmRouteMapping.Map(group, method, Prefix + path, operation, parser, permission);
    }

    private static async Task<T> Read<T>(HttpContext c, string kind)
    {
        if (!c.Request.HasJsonContentType() || c.Request.ContentLength is > 32768) throw new ArgumentException(kind + "请求必须为 JSON，且不超过 32 KiB。");
        if (c.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit) limit.MaxRequestBodySize = 32768;
        return await c.Request.ReadFromJsonAsync<T>(Json, c.RequestAborted) ?? throw new ArgumentException(kind + "字段缺失。");
    }

    private static string Secret(HttpContext context) => context.Request.Cookies[GmAccessBoundary.SessionCookie]!;
}
