using DocumentIntelligence.UI.Configurations;
using DocumentIntelligence.UI.Services;
using Duende.AccessTokenManagement.OpenIdConnect;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

var builder = WebApplication.CreateBuilder(args);

// Aspire service defaults: OpenTelemetry (traces/metrics/logs), service discovery, and base health checks.
builder.AddServiceDefaults();

var apiOptions = builder.Configuration.GetSection("DocumentIntelligenceApi").Get<ApiClientOptionsSettings>()
    ?? new ApiClientOptionsSettings();

if (!Uri.TryCreate(apiOptions.BaseUrl, UriKind.Absolute, out var apiBaseUri))
    throw new InvalidOperationException("DocumentIntelligenceApi:BaseUrl must be a valid absolute URI.");

builder.Services.Configure<ApiClientOptionsSettings>(
    builder.Configuration.GetSection("DocumentIntelligenceApi"));

var maxUploadSize = apiOptions.MaxUploadSizeInBytes;
var maxRequestBodySize = maxUploadSize + apiOptions.MultipartOverheadBytes;

builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = maxRequestBodySize;
});

builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = maxRequestBodySize;
});

// Add services to the container.
builder.Services.AddRazorPages(options =>
{
    options.Conventions.AuthorizeFolder("/");
    options.Conventions.AllowAnonymousToPage("/Error");
});

var authAuthority = builder.Configuration["Authentication:Authority"];
var authClientId = builder.Configuration["Authentication:ClientId"];

if (string.IsNullOrWhiteSpace(authAuthority))
    throw new InvalidOperationException("Authentication:Authority is required.");

if (string.IsNullOrWhiteSpace(authClientId))
    throw new InvalidOperationException("Authentication:ClientId is required.");

var allowInsecureCookies = builder.Environment.IsDevelopment()
    || builder.Configuration.GetValue<bool>("Authentication:AllowInsecureCookies");
var requireHttpsMetadata = builder.Configuration.GetValue<bool?>("Authentication:RequireHttpsMetadata")
    ?? !builder.Environment.IsDevelopment();

builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
    })
    .AddCookie(options =>
    {
        options.Cookie.Name = allowInsecureCookies
            ? "docintel-session"
            : "__Host-docintel-session";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = allowInsecureCookies
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax; // allows Keycloak top-level redirect back
    })
    .AddOpenIdConnect(OpenIdConnectDefaults.AuthenticationScheme, options =>
    {
        options.SignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
        options.Authority = authAuthority;
        options.ClientId = authClientId;
        options.ClientSecret = builder.Configuration["Keycloak:ClientSecret"];
        options.ResponseType = OpenIdConnectResponseType.Code;
        options.UsePkce = true;
        options.CallbackPath = "/signin-oidc";
        options.SignedOutCallbackPath = "/signout-callback-oidc";
        options.SaveTokens = true;
        options.GetClaimsFromUserInfoEndpoint = true;
        options.MapInboundClaims = false;
        options.RequireHttpsMetadata = requireHttpsMetadata;

        options.Scope.Clear();
        options.Scope.Add("openid");
        options.Scope.Add("profile");
        options.Scope.Add("email");

        options.ClaimActions.MapUniqueJsonKey("preferred_username", "preferred_username");
        options.ClaimActions.MapJsonKey("roles", "roles");

        options.TokenValidationParameters.NameClaimType = "preferred_username";
        options.TokenValidationParameters.RoleClaimType = "roles";

        if (allowInsecureCookies)
        {
            // Browsers drop SameSite=None cookies without Secure over plain HTTP (breaks /signin-oidc).
            options.CorrelationCookie.SameSite = SameSiteMode.Lax;
            options.CorrelationCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            options.NonceCookie.SameSite = SameSiteMode.Lax;
            options.NonceCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        }
    });

builder.Services.AddHttpContextAccessor();

builder.Services.AddOpenIdConnectAccessTokenManagement();

builder.Services.AddHttpClient("DocumentIntelligenceApi", client =>
{
    client.BaseAddress = apiBaseUri;
    client.Timeout = apiOptions.Timeout;
})
.AddUserAccessTokenHandler();

builder.Services.AddAuthorization();

builder.Services.AddScoped<IDocumentService, DocumentService>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

// Handle oversized form uploads before antiforgery/model binding turns them into a blank 400 page.
app.Use(async (context, next) =>
{
    if (HttpMethods.IsPost(context.Request.Method) &&
        context.Request.ContentLength > maxRequestBodySize)
    {
        context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
        context.Response.ContentType = "text/plain; charset=utf-8";
        await context.Response.WriteAsync(
            $"File is too large. Maximum allowed size is {FileSizeFormatter.Format(maxUploadSize)}.");
        return;
    }

    await next();
});

app.UseRouting();

app.UseAuthentication(); 
app.UseAuthorization();


app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();

app.MapDefaultEndpoints();

app.Run();
