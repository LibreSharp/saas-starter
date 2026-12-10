// Starts everything the app needs in development, with one command:
//
//   dotnet run --project src/ApiHost.AppHost
//
// and opens the Aspire dashboard, which shows each part's logs, and the API's traces and metrics
// (the API sends them to the dashboard over OpenTelemetry; see Observability/). The API, the Vite
// dev server and the email links keep the addresses they have without Aspire (5133 and 5173).
var builder = DistributedApplication.CreateBuilder(args);

// PostgreSQL with its data in a volume, so it survives restarts. The password is fixed because
// the data outlives it: a new password on every run couldn't open the old data. Development only.
// The image tags here and for Mailpit match docker-compose.yml's (Aspire's defaults can be older);
// Dependabot doesn't update these.
var postgresPassword = builder.AddParameter("postgres-password", "postgres", secret: true);
var postgres = builder.AddPostgres("postgres", password: postgresPassword)
    .WithImageTag("19-alpine")
    .WithDataVolume()
    .WithLifetime(ContainerLifetime.Persistent);
#if (IsMarten)
var database = postgres.AddDatabase("Marten", databaseName: "apihost");
#else
var database = postgres.AddDatabase("Postgres", databaseName: "apihost");
#endif
#if (Identity)

// Catches every email the app sends; open it from the dashboard.
var mailpit = builder.AddMailPit("mailpit")
    .WithImageTag("v1.34.1");
var smtp = mailpit.GetEndpoint("smtp");
#endif

// The API project, run with its "http" launch profile (Properties/launchSettings.json).
var api = builder.AddDotnetProject("api", "../ApiHost/ApiHost.csproj", options => options.LaunchProfileName = "http")
    .WithReference(database)
    .WaitFor(database)
#if (Identity)
    .WithEnvironment("Email__Smtp__Host", smtp.Property(EndpointProperty.Host))
    .WithEnvironment("Email__Smtp__Port", smtp.Property(EndpointProperty.Port))
    .WaitFor(mailpit)
#endif
    .WithHttpHealthCheck("/health/ready");

// The React app's dev server, which forwards /api to the API (vite.config.ts).
builder.AddViteApp("client", "../Client")
    .WithEndpoint("http", endpoint => endpoint.Port = 5173)
    .WithReference(api)
    .WaitFor(api);

builder.Build().Run();
