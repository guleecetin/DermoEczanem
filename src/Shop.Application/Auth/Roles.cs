namespace Shop.Application.Auth;

/// <summary>
/// Rol isimleri tek yerde sabit. "Admin" yazısını 20 yere elle yazarsak
/// birinde "admin" yazınca yetki kontrolü sessizce bozulur.
/// </summary>
public static class Roles
{
    public const string Admin = "Admin";
    public const string Dealer = "Dealer";
    public const string Customer = "Customer";

    public static readonly string[] All = [Admin, Dealer, Customer];
}

public static class Policies
{
    public const string AdminOnly = "AdminOnly";
}
