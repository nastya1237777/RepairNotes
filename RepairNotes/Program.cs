var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddJsonFile("appsettings.json", optional: false, reloadOnChange: true);

// ¬Œ«¬–¿Ÿ¿≈Ã —≈——»»
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.Name = "RepairPlanner.Session";
});

builder.Services.AddControllersWithViews();

var app = builder.Build();

// ¬¿∆ÕŒ: —Õ¿◊¿À¿ —≈——»»
app.UseSession();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Auth}/{action=Login}/{id?}");

app.Run();