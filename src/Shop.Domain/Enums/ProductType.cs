namespace Shop.Domain.Enums;

/// <summary>
/// YASAL KURAL: Bu enum'da "İlaç" (Drug) değeri bilerek YOK.
/// İlaçların internetten satışı yasak. Enum'da olmayan değer sisteme giremez;
/// kural dokümanda değil, kodun kendisinde. (Mülakatta "make illegal states unrepresentable" diye anlatılır.)
/// </summary>
public enum ProductType
{
    Cosmetic = 1,       // Kozmetik — ÜTS bildirim numarası gerekir
    Dermocosmetic = 2,  // Dermokozmetik — kozmetik mevzuatına tabi, ÜTS gerekir
    FoodSupplement = 3, // Takviye edici gıda — Tarım ve Orman Bakanlığı onay/kayıt no gerekir
    PersonalCare = 4,   // Diş fırçası, mendil vb. genel ürünler
    BabyCare = 5        // Biberon, emzik vb.
}
