using HelpDesk.Api.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddHelpDeskTelemetry();
builder.AddHelpDeskData();
builder.AddHelpDeskWolverine();
builder.AddHelpDeskAuth();
builder.AddHelpDeskCors();
builder.AddHelpDeskRateLimiting();
builder.AddHelpDeskRealtime();
builder.AddHelpDeskStorage();
builder.AddHelpDeskApiDocs();

var app = builder.Build();

app.MapDefaultEndpoints();
app.UseHelpDeskCors();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.MapHelpDeskApiDocs();
app.MapHelpDeskRealtime();
app.MapHelpDeskEndpoints();

app.Run();