using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ECommerce.Application.Features.Auth;

namespace ECommerce.Api.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class ApiTests(ApiFactory factory)
{
    private sealed record IdResponse(Guid Id);

    private async Task<HttpClient> SignedInAsync(string email, string password)
    {
        var client = factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/auth/login", new LoginCommand(email, password));
        login.EnsureSuccessStatusCode();
        var tokens = await login.Content.ReadFromJsonAsync<AuthTokens>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens!.AccessToken);
        return client;
    }

    private async Task<HttpClient> NewCustomerAsync()
    {
        var email = $"c{Guid.NewGuid():N}@example.test";
        const string password = "Customer-Passw0rd!";
        var register = await factory.CreateClient().PostAsJsonAsync("/api/auth/register", new RegisterCommand(email, password, "Sara", "Ali"));
        register.StatusCode.Should().Be(HttpStatusCode.Created);
        return await SignedInAsync(email, password);
    }

    [Fact]
    public async Task Health_is_reported()
    {
        var response = await factory.CreateClient().GetAsync("/health");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_wrong_password_is_unauthorized()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginCommand(ApiFactory.AdminEmail, "wrong"));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task The_cart_requires_sign_in()
    {
        var response = await factory.CreateClient().GetAsync("/api/cart");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_customer_cannot_use_admin_endpoints()
    {
        var customer = await NewCustomerAsync();

        var response = await customer.PostAsJsonAsync("/api/admin/brands", new { Name = "Nope" });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task An_unknown_product_is_not_found()
    {
        var response = await factory.CreateClient().GetAsync($"/api/products/{Guid.NewGuid()}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Invalid_input_returns_validation_problem()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/auth/register", new RegisterCommand("", "x", "", ""));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task A_customer_can_buy_a_published_product()
    {
        var admin = await SignedInAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        var brand = await (await admin.PostAsJsonAsync("/api/admin/brands", new { Name = $"Brand {Guid.NewGuid():N}" })).Content.ReadFromJsonAsync<IdResponse>();
        var category = await (await admin.PostAsJsonAsync("/api/admin/categories", new { Name = $"Shirts {Guid.NewGuid():N}" })).Content.ReadFromJsonAsync<IdResponse>();
        var product = await (await admin.PostAsJsonAsync("/api/admin/products", new
        {
            Name = "Linen shirt", Description = "Relaxed fit", BrandId = brand!.Id, CategoryId = category!.Id, Price = 40m,
        })).Content.ReadFromJsonAsync<IdResponse>();
        var variant = await (await admin.PostAsJsonAsync($"/api/admin/products/{product!.Id}/variants", new
        {
            Sku = $"SKU-{Guid.NewGuid():N}"[..20], Size = "M", Color = "White", InitialStock = 3,
        })).Content.ReadFromJsonAsync<IdResponse>();
        (await admin.PostAsync($"/api/admin/products/{product.Id}/publish", null)).EnsureSuccessStatusCode();

        var customer = await NewCustomerAsync();
        var address = await (await customer.PostAsJsonAsync("/api/account/me/addresses", new
        {
            Label = "Home", RecipientName = "Sara Ali", Phone = "+9647700000000", Street = "12 Main St", City = "Karbala", Country = "Iraq",
        })).Content.ReadFromJsonAsync<IdResponse>();
        (await customer.PostAsJsonAsync("/api/cart/items", new { ProductId = product.Id, VariantId = variant!.Id, Quantity = 2 }))
            .EnsureSuccessStatusCode();

        var checkout = await customer.PostAsJsonAsync("/api/orders/checkout", new { AddressId = address!.Id });

        checkout.StatusCode.Should().Be(HttpStatusCode.Created);
        var order = await checkout.Content.ReadFromJsonAsync<CheckoutResponse>();
        order!.Total.Should().Be(80m);
        order.PaymentUrl.Should().NotBeNull();

        var someoneElse = await NewCustomerAsync();
        (await someoneElse.GetAsync($"/api/orders/{order.OrderId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private sealed record CheckoutResponse(Guid OrderId, string OrderNumber, decimal Total, string Currency, Uri? PaymentUrl);
}
