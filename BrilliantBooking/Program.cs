using BrilliantBooking.Components;
using BrilliantBooking.Services;
using CommonData.Session;
using Data.Services;
using FDM;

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
                options.IdleTimeout = TimeSpan.FromMinutes(30);
                //options.Cookie.HttpOnly = true;
                //options.Cookie.IsEssential = true;
                options.Cookie.Name = "BrilliantBooking.Session"; // Custom session cookie name
            });

            builder.Services.AddScoped<GlobalPreProcessor>();
            builder.Services.AddScoped<SessionService>();
            builder.Services.AddScoped<NHibernateSessionScope>();
            builder.Services.AddScoped<SiteService>();
            builder.Services.AddScoped<BookingUiStateService>();
            builder.Services.AddScoped<LoadingService>();
            builder.Services.AddScoped<IMessageBoxService , MessageBoxService>();
            builder.Services.AddScoped<IDashboardFDM , DashboardFDM>();

            //Connection connection = new()
            //{
            //    DataBaseName = "BrilliantBooking" ,
            //    User = "sa" ,
            //    Password = "123456"
            //};
            //await connection.SessionConnect();
            await Connection.DataBaseConnect(new Connection()
            {
                DataBaseName = "BrilliantBooking"
            });
            _= Task.Run( () => new FDM.StartFDM().Init());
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