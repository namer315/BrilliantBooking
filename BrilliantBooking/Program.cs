using BrilliantBooking.Components;
using BrilliantBooking.Services;
using CommonData.Session;
using Data.Common;
using Data.Services;
using Data.VO.Restaurant;
using FDM;
using Microsoft.AspNetCore.Components.Server;
using Microsoft.AspNetCore.SignalR;

public partial class Program
{
    private static async Task Main(string[] args)
    {
        try
        {
            var builder = WebApplication.CreateBuilder(args);

            // Add services to the container.
            builder.Services.AddRazorComponents()
                .AddInteractiveServerComponents();

            // In the services section, before builder.Build()
            // Add distributed cache and session services
            builder.Services.AddDistributedMemoryCache();
            builder.Services.AddHttpContextAccessor();
            builder.Services.AddSession(options =>
            {
                options.IdleTimeout = TimeSpan.FromHours(8);
                options.Cookie.HttpOnly = true;
                options.Cookie.IsEssential = true;
                options.Cookie.SameSite = Microsoft.AspNetCore.Http.SameSiteMode.Lax;
                options.Cookie.MaxAge = TimeSpan.FromHours(8);
                options.Cookie.Name = "BrilliantBooking.Session"; // Custom session cookie name
            });
            builder.Services.Configure<CircuitOptions>(options =>
            {
                options.DisconnectedCircuitRetentionPeriod = TimeSpan.FromHours(1);
            });
            builder.Services.Configure<HubOptions>(options =>
            {
                options.ClientTimeoutInterval = TimeSpan.FromSeconds(60);
                options.KeepAliveInterval = TimeSpan.FromSeconds(15);
                options.HandshakeTimeout = TimeSpan.FromSeconds(15);
            });

            builder.Services.AddScoped<GlobalPreProcessor>();
            builder.Services.AddScoped<SessionService>();
            builder.Services.AddScoped<NHibernateSessionScope>();
            builder.Services.AddScoped<SiteService>();
            builder.Services.AddScoped<BookingUiStateService>();
            builder.Services.AddScoped<LoadingService>();
            builder.Services.AddScoped<IMessageBoxService , MessageBoxService>();

            //Connection connection = new()
            //{
            //    DataBaseName = "BrilliantBooking" ,
            //    User = "sa" ,
            //    Password = "123456"
            //};
            //await connection.SessionConnect();
            try
            {
                await Connection.DataBaseConnect(new Connection()
                {
                    DataBaseName = "BrilliantBooking"
                });
                _ = Task.Run(() => new FDM.StartFDM().Init());
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(
                    $"Database initialization failed; continuing with discovery error handling: {ex.Message}");
            }
            // update DB

            var app = builder.Build();

            app.UseExceptionHandler("/Error" , createScopeForErrors: true);
            // Configure the HTTP request pipeline.
            if (!app.Environment.IsDevelopment())
            {
                //app.UseExceptionHandler("/Error" , createScopeForErrors: true);
                // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
                app.UseHsts();
            }
            app.UseStatusCodePagesWithReExecute("/not-found" , createScopeForStatusCodePages: true);
            app.UseHttpsRedirection();
            // In the pipeline, after app.UseHttpsRedirection() and before app.MapRazorComponents<App>()
            app.UseSession();

            app.MapGet("/session/status" , async (HttpContext context) =>
            {
                await context.Session.LoadAsync();
                string? userSession = context.Session.GetString(NameKeys.UserSessionKey);
                await context.Session.CommitAsync();

                bool authenticated = !string.IsNullOrWhiteSpace(userSession)
                    && !userSession.Equals("null" , StringComparison.OrdinalIgnoreCase);

                return Results.Json(new { authenticated });
            });

            app.MapGet("/session/touch" , async (HttpContext context) =>
            {
                await context.Session.LoadAsync();
                await context.Session.CommitAsync();
                return Results.NoContent();
            });

            app.MapGet("/api/restaurants/photos/{photoId:guid}" , async (Guid photoId, HttpContext context) =>
            {
                RestaurantPhotoVO photo = await new RestaurantFDM().GetRestaurantPhotoBy(photoId);
                if (photo?.Photo is not { Length: > 0 })
                {
                    return Results.NotFound();
                }

                context.Response.Headers.CacheControl = "public, max-age=86400";
                return Results.File(photo.Photo, "image/jpeg", enableRangeProcessing: true);
            });

            app.Use(async (context , next) =>
            {
                var preProcessor = context.RequestServices
                    .GetRequiredService<GlobalPreProcessor>();

                await preProcessor.PreProcessAsync(context);

                await next();

            });
            #if DEBUG

            // Redirect root URL (/) to Swagger UI
            //app.Use(async (context , next) =>
            //{
            //    if (context.Request.Path == "/")
            //    {
            //        context.Response.Redirect("/App/Restaurant/New");
            //        return;
            //    }
            //    await next();
            //});
            #endif

            app.UseAntiforgery();

            app.MapStaticAssets();
            app.MapRazorComponents<App>()
                .AddInteractiveServerRenderMode();

            app.Run();
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex);
        }
    }
}