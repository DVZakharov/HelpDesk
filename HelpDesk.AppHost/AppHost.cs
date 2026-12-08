var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder.AddPostgres("postgres")
    .WithDataVolume()
    .WithPgAdmin();
var apiDb = postgres.AddDatabase("helpdesk");
var keycloakDb = postgres.AddDatabase("keycloak-db");

var keycloak = builder.AddKeycloak("keycloak", 8000)
    .WithRealmImport("../keycloak/realms")
    .WithEnvironment("KC_DB", "postgres")
    .WithEnvironment("KC_DB_URL_HOST", postgres.Resource.Name)
    .WithEnvironment("KC_DB_URL_PORT", "5432")
    .WithEnvironment("KC_DB_URL_DATABASE", "keycloak-db")
    .WithEnvironment("KC_DB_USERNAME", postgres.Resource.UserNameReference)
    .WithEnvironment("KC_DB_PASSWORD", postgres.Resource.PasswordParameter)
    .WithEnvironment("KC_HEALTH_ENABLED", "true")
    .WaitFor(keycloakDb)
    .WithExternalHttpEndpoints();

var redis = builder.AddRedis("redis").WithRedisInsight();

var rustfs = builder.AddRustFs("rustfs")
    .WithDataVolume()
    .WithEnvironment("RUSTFS_CORS_ALLOWED_ORIGINS", "http://localhost:5173");
rustfs.AddBucket("attachments");

var api = builder.AddDotnetProject("api", "../HelpDesk.Api/HelpDesk.Api.csproj")
    .WithReference(apiDb).WaitFor(apiDb)
    .WithReference(keycloak).WaitFor(keycloak)
    .WithReference(rustfs).WaitFor(rustfs)
    .WithReference(redis).WaitFor(redis)
    .WithReplicas(2)
    .WithEnvironment("ASPNETCORE_FORWARDEDHEADERS_ENABLED", "true")
    .WithHttpHealthCheck("/health")
    .WithOtlpExporter()
    .WithUrlForEndpoint("https", url => { url.Url = "/scalar"; url.DisplayText = "API docs"; });

var gateway = builder.AddYarp("gateway")
    .WithConfiguration(yarp =>
    {
        yarp.AddRoute("/api/{**catch-all}", api.GetEndpoint("http"));
        yarp.AddRoute("/hubs/{**catch-all}", api.GetEndpoint("http"));
    })
    .WaitFor(api);

var web = builder.AddJavaScriptApp("web", "../HelpDesk.Web")
    .WithHttpEndpoint(port: 5173, env: "PORT")
    .WithEnvironment("VITE_API_URL", gateway.GetEndpoint("http"))
    .WithEnvironment("VITE_KEYCLOAK_URL", keycloak.GetEndpoint("http"))
    .WaitFor(gateway);

builder.Build().Run();