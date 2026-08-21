using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using RMJHR_Gym_Management_System.Data;
using RMJHR_Gym_Management_System.Models;
using RMJHR_Gym_Management_System.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));
builder.Services.Configure<AppDateTimeOptions>(builder.Configuration.GetSection("AppDateTime"));
builder.Services.AddSingleton<IAppDateTimeProvider, AppDateTimeProvider>();
builder.Services.AddScoped<IEquipmentService, EquipmentService>();
builder.Services.AddScoped<IInventoryService, InventoryService>();
builder.Services.AddScoped<IStockInService, StockInService>();
builder.Services.AddScoped<IStockReportService, StockReportService>();
builder.Services.AddScoped<IAdministratorPinService, AdministratorPinService>();
builder.Services.AddScoped<IMembershipService, MembershipService>();
builder.Services.AddScoped<IAttendanceService, AttendanceService>();
builder.Services.AddScoped<IAttendanceQueueAuthService, AttendanceQueueAuthService>();
builder.Services.AddScoped<IAdminAuthService, AttendanceQueueAuthService>();
builder.Services.AddScoped<INotificationSummaryService, NotificationSummaryService>();
builder.Services.AddScoped<IUserManagementService, UserManagementService>();
builder.Services.AddScoped<IGlobalSearchService, GlobalSearchService>();
builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = AdminAuth.Scheme;
        options.DefaultChallengeScheme = AdminAuth.Scheme;
        options.DefaultSignInScheme = AdminAuth.Scheme;
    })
    .AddCookie(AdminAuth.Scheme, options =>
    {
        options.LoginPath = "/Login";
        options.AccessDeniedPath = "/Login";
        options.Cookie.Name = "RMJHR.Admin";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.SlidingExpiration = true;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
    })
    .AddCookie(AttendanceQueueAuth.Scheme, options =>
    {
        options.LoginPath = "/Login";
        options.AccessDeniedPath = "/Login";
        options.Cookie.Name = "RMJHR.AttendanceQueue";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.SlidingExpiration = true;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
    });
builder.Services.AddRazorPages();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();

app.Use(async (context, next) =>
{
    var path = context.Request.Path;
    var queueAuth = await context.AuthenticateAsync(AttendanceQueueAuth.Scheme);
    var queueUser = queueAuth.Succeeded && AttendanceQueueAuth.IsQueueUser(queueAuth.Principal!);
    if (queueUser || path.StartsWithSegments("/Attendance"))
    {
        context.Response.Headers.CacheControl = "no-store, no-cache, must-revalidate, max-age=0";
        context.Response.Headers.Pragma = "no-cache";
        context.Response.Headers.Expires = "0";
    }

    if (queueUser)
    {
        if (path.StartsWithSegments("/Attendance/Login"))
        {
            context.Response.Redirect("/Attendance/Queue");
            return;
        }

        if (!path.StartsWithSegments("/Attendance/Queue") && !path.StartsWithSegments("/Attendance/Logout") && !path.StartsWithSegments("/Logout"))
        {
            context.Response.Redirect("/Attendance/Queue");
            return;
        }
    }

    var isPublicPath =
        path.StartsWithSegments("/Login") ||
        path.StartsWithSegments("/Logout") ||
        path.StartsWithSegments("/Error") ||
        path.StartsWithSegments("/Attendance") ||
        path.StartsWithSegments("/css") ||
        path.StartsWithSegments("/js") ||
        path.StartsWithSegments("/lib") ||
        path.StartsWithSegments("/favicon.ico");

    if (!isPublicPath && context.User.Identity?.IsAuthenticated != true)
    {
        context.Response.Redirect("/Login");
        return;
    }

    await next();
});

app.UseAuthorization();

app.MapRazorPages();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    var clock = scope.ServiceProvider.GetRequiredService<IAppDateTimeProvider>();
    db.Database.Migrate();
    var initialAdmin = db.Users.FirstOrDefault(item =>
        item.Username == "rmjhr" ||
        item.Email == "admin@rmjhrgym.com");
    if (initialAdmin is null)
    {
        var setupAdmin = db.Users.FirstOrDefault(item => item.Username == "admin" && item.FullName == "Attendance Administrator");
        if (setupAdmin is null)
        {
            db.Users.Add(CreateInitialAdmin(clock));
        }
        else
        {
            setupAdmin.FullName = "RMJHR";
            setupAdmin.Username = "rmjhr";
            setupAdmin.Email = "admin@rmjhrgym.com";
            setupAdmin.Password = AttendanceQueueAuthService.HashPassword("Admin@123");
            setupAdmin.Role = "Admin";
            setupAdmin.IsActive = true;
        }
        db.SaveChanges();
    }
}

app.Run();

static User CreateInitialAdmin(IAppDateTimeProvider clock) => new()
{
    FullName = "RMJHR" +
    "" +
    "" +
    "",
    Username = "rmjhr",
    Email = "admin@rmjhrgym.com",
    Password = AttendanceQueueAuthService.HashPassword("Admin@123"),
    Role = "Admin",
    IsActive = true,
    CreatedAt = clock.Now
};
