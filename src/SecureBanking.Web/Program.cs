var builder = WebApplication.CreateBuilder
(
    new WebApplicationOptions
    {
        Args = args,
        WebRootPath = "public"
    }
);

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler(errorApp => errorApp.Run(context => context.Response.WriteAsync("An unexpected error occurred.")));
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseDefaultFiles();
app.UseStaticFiles();

app.Run();

// Expose the entry point so integration tests can start the real app.
public partial class Program { }
