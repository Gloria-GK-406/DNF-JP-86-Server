using Dfo.Server.Abstractions.Execution;
using Dfo.Server.HttpApi;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.DataProtection;

namespace Dfo.Server.GmWeb;

public sealed class GmWebModule(IConfiguration configuration) : IHttpApiFeature
{
    private readonly GmWebOptions options = GmWebOptions.FromConfiguration(configuration);
    public bool Enabled => options.Enabled;
    public Uri? ListenUrl => options.ListenUrl;
    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton(options);
        // The gate status names the GM back office from this. A plain service rather than an
        // IHttpApiFeature member: the feature contract is generic HTTP assembly with no notion of an admin
        // page, and this runs only for an enabled GmWeb, so a Host without one contributes nothing.
        services.AddSingleton(new GateAdminAddress(new Uri(options.ListenUrl!, "gm/").AbsoluteUri));
        services.AddDataProtection().UseEphemeralDataProtectionProvider();
        services.AddAntiforgery(options => { options.HeaderName = "X-GM-CSRF"; options.Cookie.Name = "Dfo.Gm.Csrf"; options.Cookie.SameSite = SameSiteMode.Strict; options.Cookie.HttpOnly = true; });
        services.AddSingleton<GmLoginLimiter>();
        services.AddKeyedSingleton(GmLoginLimiter.PlayerKey, (provider, _) => new GmLoginLimiter(provider.GetRequiredService<TimeProvider>()));
        services.AddSingleton<PlayerRequestLimiter>();
        services.AddSingleton<GmIconPackStore>();
        services.AddHostedService<GmBootstrapService>();
    }
    public void ConfigureMiddleware(IApplicationBuilder application)
    {
        // #305: only with configured proxies, and only on the GmWeb listener, so the gate port and an
        // unconfigured back office keep the connection's own address and scheme. Runs before the
        // boundary, so HTTPS, same-origin, cookie Secure and the login limiter see the resolved values.
        if (options.TrustedProxies.Count != 0)
        {
            var forwarded = new ForwardedHeadersOptions
            {
                ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
                ForwardLimit = 1,
            };
            // The defaults trust 127.0.0.0/8 and ::1; only the configured addresses may forward.
            forwarded.KnownIPNetworks.Clear();
            forwarded.KnownProxies.Clear();
            foreach (var proxy in options.TrustedProxies) forwarded.KnownProxies.Add(proxy);
            var port = options.ListenUrl!.Port;
            application.UseWhen(context => context.Connection.LocalPort == port, branch => branch.UseForwardedHeaders(forwarded));
        }
        application.UseMiddleware<GmAccessBoundary>();
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        // Every GM route is a GM CMD unless it is marked OutsideGameplay with its spec appendix B row.
        var group = endpoints.MapGroup("").WithMetadata(new HttpListenerScope(options.ListenUrl!.Port))
            .RunsOnGameplay(GameplayCallSource.Gm, bodyLimit: 32768);
        group.MapGet("/api/gm/v1/health", () => Results.Ok(new { status = "ready" }))
            .WithMetadata(new GmPublicEndpoint(), new OutsideGameplay("不碰玩法状态的 HTTP 路由：常量"));
        GmAuthenticationEndpoints.Map(group);
        GmPlayerDirectoryEndpoints.Map(group);
        GmOfficialMailEndpoints.Map(group);
        GmCeraEndpoints.Map(group);
        GmInitializationEndpoints.Map(group);
        GmDailyRefillEndpoints.Map(group);
        GmEventsEndpoints.Map(group);
        GmWeeklyAttendanceEndpoints.Map(group);
        GmJoustEndpoints.Map(group);
        GmServerInfoEndpoints.Map(group, options);
        GmItemEndpoints.Map(group);
        GmPlayerPortalEndpoints.Map(group);
        PlayerPortalEndpoints.Map(group);
        group.MapGet("/gm/{**path}", ServePage).WithMetadata(new OutsideGameplay("不碰玩法状态的 HTTP 路由：静态文件"));
    }

    private static IResult ServePage(HttpContext context, string? path)
    {
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "wwwroot", "gm"));
        var name = string.IsNullOrEmpty(path) ? "index.html" : path;
        var candidate = Path.GetFullPath(Path.Combine(root, name));
        if (!candidate.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            return Results.NotFound();
        if (!File.Exists(candidate))
        {
            if (Path.HasExtension(name) || name.StartsWith("assets/", StringComparison.Ordinal))
                return Results.NotFound();
            candidate = Path.Combine(root, "index.html");
        }
        if (!File.Exists(candidate)) return Results.Problem("GM 页面尚未构建。", statusCode: 503);
        context.Response.Headers.CacheControl = Path.GetFileName(candidate) == "index.html"
            ? "no-cache" : "public,max-age=31536000,immutable";
        new FileExtensionContentTypeProvider().TryGetContentType(candidate, out var contentType);
        return Results.File(candidate, contentType ?? "application/octet-stream");
    }
}
