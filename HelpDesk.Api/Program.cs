using HelpDesk.Api.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddHelpDeskTelemetry();
builder.AddHelpDeskData();
builder.AddHelpDeskWolverine();
builder.AddHelpDeskAuth();
builder.AddHelpDeskApiDocs();

var app = builder.Build();

app.MapDefaultEndpoints();
app.UseAuthentication();
app.UseAuthorization();
app.MapHelpDeskApiDocs();
app.MapHelpDeskEndpoints();

app.Run();