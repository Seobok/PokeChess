using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using PokeChess.Server.Manager;

var builder=WebApplication.CreateBuilder(args);
builder.Logging.AddSimpleConsole(o=>{o.IncludeScopes=true;o.SingleLine=true;o.TimestampFormat="yyyy-MM-ddTHH:mm:ss.fffzzz ";});
builder.Logging.AddFilter("RemoteRequests",LogLevel.Information);
builder.Logging.AddFilter("PokeChess.Server.Manager.UnityAuthority",LogLevel.Information);
builder.WebHost.ConfigureKestrel(o=>{o.Limits.MaxRequestBodySize=8192;o.Limits.RequestHeadersTimeout=TimeSpan.FromSeconds(10);});
var options=builder.Configuration.GetSection("Manager").Get<ManagerOptions>()??new();options.Validate();
builder.Services.AddSingleton(options);
builder.Services.AddSingleton<IUnityAuthority>(p=>new UnityAuthority(new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(10)},options,p.GetRequiredService<ILogger<UnityAuthority>>()));
builder.Services.AddSingleton<Allocations>();builder.Services.AddHostedService(p=>p.GetRequiredService<Allocations>());
builder.Services.AddRateLimiter(o=>{o.RejectionStatusCode=429;o.OnRejected=async(c,ct)=>{c.HttpContext.Response.Headers.RetryAfter="60";await c.HttpContext.Response.WriteAsJsonAsync(new{error="manager_rate_limited",requestId=c.HttpContext.TraceIdentifier},ct);};o.GlobalLimiter=PartitionedRateLimiter.Create<HttpContext,string>(c=>RateLimitPartition.GetFixedWindowLimiter(c.Connection.RemoteIpAddress?.ToString()??"unknown",_=>new FixedWindowRateLimiterOptions{PermitLimit=120,Window=TimeSpan.FromMinutes(1),QueueLimit=0}));});
var app=builder.Build();
app.Use(async(c,next)=>{
    var log=c.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("RemoteRequests");
    using var scope=log.BeginScope("requestId={RequestId}",c.TraceIdentifier);
    c.Response.Headers["X-Request-ID"]=c.TraceIdentifier;
    var start=System.Diagnostics.Stopwatch.StartNew();
    try{await next(c);}finally{log.LogInformation("Remote request requestId={RequestId} operation={Operation} status={Status} elapsedMs={Elapsed}",c.TraceIdentifier,c.GetEndpoint()?.DisplayName??"unknown",c.Response.StatusCode,start.ElapsedMilliseconds);}
});
app.UseRateLimiter();
app.Use(async(c,next)=>{
    c.Response.Headers.CacheControl="no-store";c.Response.Headers["X-Content-Type-Options"]="nosniff";
    if(!c.Request.IsHttps){c.Response.StatusCode=400;await c.Response.WriteAsJsonAsync(new{error="https_required"});return;}
    try {
        var header=c.Request.Headers.Authorization.ToString();if(!header.StartsWith("Bearer ",StringComparison.Ordinal)||header.Length>8200)throw new ApiFault(401,"authentication_required");
        var token=header[7..];var identity=app.Services.GetRequiredService<IUnityAuthority>();
        c.Items["player"]=await identity.VerifyPlayer(token,c.RequestAborted);c.Items["bearer"]=token;
        await next(c);
    }catch(ApiFault e){c.Response.StatusCode=e.Status;if(e.RetryAfterSeconds>0)c.Response.Headers.RetryAfter=e.RetryAfterSeconds.ToString();app.Logger.LogWarning("Remote request failed requestId={RequestId} code={Code} status={Status}",c.TraceIdentifier,e.Message,e.Status);await c.Response.WriteAsJsonAsync(new{error=e.Message,requestId=c.TraceIdentifier});}
    catch(OperationCanceledException){if(!c.RequestAborted.IsCancellationRequested){c.Response.StatusCode=503;await c.Response.WriteAsJsonAsync(new{error="upstream_timeout"});}}
    catch(Exception){c.Response.StatusCode=503;await c.Response.WriteAsJsonAsync(new{error="service_unavailable"});}
});
app.MapPost("/v1/rooms/{room}/start",async(string room,MatchInfo request,HttpContext c,Allocations allocations)=>Results.Ok(await allocations.Start((string)c.Items["player"]!,(string)c.Items["bearer"]!,room,request,c.RequestAborted)));
app.MapPost("/v1/rooms/{room}/matches/{match}/ticket",async(string room,string match,HttpContext c,Allocations allocations)=>Results.Ok(await allocations.Ticket((string)c.Items["player"]!,(string)c.Items["bearer"]!,room,match,c.RequestAborted)));
app.MapPost("/v1/rooms/{room}/matches/{match}/cancel",async(string room,string match,HttpContext c,Allocations allocations)=>{await allocations.Cancel((string)c.Items["player"]!,(string)c.Items["bearer"]!,room,match,c.RequestAborted);return Results.NoContent();});
app.Run();
