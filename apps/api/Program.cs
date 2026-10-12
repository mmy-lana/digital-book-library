var builder=WebApplication.CreateBuilder(args); builder.WebHost.UseUrls("http://0.0.0.0:8106"); var app=builder.Build(); app.MapGet("/health",()=>Results.Ok(new {status="ok"})); app.Run();
