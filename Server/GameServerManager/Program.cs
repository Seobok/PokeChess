using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using PokeChess.Server.Manager;

var builder=WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(o=>{o.Limits.MaxRequestBodySize=8192;o.Limits.RequestHeadersTimeout=TimeSpan.FromSeconds(10);});
var options=builder.Configuration.GetSection("Manager").Get<ManagerOptions>()??new();options.Validate();
builder.Services.AddSingleton(options);
builder.Services.AddSingleton<IUnityAuthority>(_=>new UnityAuthority(new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(10)},options));
builder.Services.AddSingleton<Allocations>();builder.Services.AddHostedService(p=>p.GetRequiredService<Allocations>());
builder.Services.AddRateLimiter(o=>{o.RejectionStatusCode=429;o.GlobalLimiter=PartitionedRateLimiter.Create<HttpContext,string>(c=>RateLimitPartition.GetFixedWindowLimiter(c.Connection.RemoteIpAddress?.ToString()??"unknown",_=>new FixedWindowRateLimiterOptions{PermitLimit=120,Window=TimeSpan.FromMinutes(1),QueueLimit=0}));});
var app=builder.Build();app.UseRateLimiter();
app.Use(async(c,next)=>{
    c.Response.Headers.CacheControl="no-store";c.Response.Headers["X-Content-Type-Options"]="nosniff";
    if(!c.Request.IsHttps){c.Response.StatusCode=400;await c.Response.WriteAsJsonAsync(new{error="https_required"});return;}
    try {
        var header=c.Request.Headers.Authorization.ToString();if(!header.StartsWith("Bearer ",StringComparison.Ordinal)||header.Length>8200)throw new ApiFault(401,"authentication_required");
        var token=header[7..];var identity=app.Services.GetRequiredService<IUnityAuthority>();
        c.Items["player"]=await identity.VerifyPlayer(token,c.RequestAborted);c.Items["bearer"]=token;
        await next(c);
    }catch(ApiFault e){c.Response.StatusCode=e.Status;await c.Response.WriteAsJsonAsync(new{error=e.Message});}
    catch(OperationCanceledException){if(!c.RequestAborted.IsCancellationRequested){c.Response.StatusCode=503;await c.Response.WriteAsJsonAsync(new{error="upstream_timeout"});}}
    catch(Exception){c.Response.StatusCode=503;await c.Response.WriteAsJsonAsync(new{error="service_unavailable"});}
});
app.MapPost("/v1/rooms/{room}/start",async(string room,MatchInfo request,HttpContext c,Allocations allocations)=>Results.Ok(await allocations.Start((string)c.Items["player"]!,(string)c.Items["bearer"]!,room,request,c.RequestAborted)));
app.MapPost("/v1/rooms/{room}/matches/{match}/ticket",async(string room,string match,HttpContext c,Allocations allocations)=>Results.Ok(await allocations.Ticket((string)c.Items["player"]!,(string)c.Items["bearer"]!,room,match,c.RequestAborted)));
app.MapPost("/v1/rooms/{room}/matches/{match}/cancel",async(string room,string match,HttpContext c,Allocations allocations)=>{await allocations.Cancel((string)c.Items["player"]!,(string)c.Items["bearer"]!,room,match,c.RequestAborted);return Results.NoContent();});
app.Run();
