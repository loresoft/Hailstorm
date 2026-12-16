using AspNetCore.SecurityKey;

namespace Shopping.Service;

public static class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        // reads the valid keys from the SecurityKey setting
        builder.Services.AddSecurityKey();

        // checks the data annotations of the request models
        builder.Services.AddValidation();
        builder.Services.AddProblemDetails();

        builder.Services.AddSingleton<ShopStore>();

        var app = builder.Build();

        app.MapProducts();
        app.MapCarts().RequireSecurityKey();
        app.MapOrders().RequireSecurityKey();

        app.Run();
    }
}
