using NovelForgeEngine.API.Extensions;

var builder = WebApplication.CreateSlimBuilder(args);

builder.Services.AddNovelForgeApi(builder.Configuration);

var app = builder.Build();

app.MapNovelForgeEndpoints();

app.Run();
