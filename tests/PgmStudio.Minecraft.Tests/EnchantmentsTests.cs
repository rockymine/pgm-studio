using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Minecraft.Tests;

/// <summary>The names an enchantment is stated by.</summary>
public class EnchantmentsTests
{
    [Test]
    [Arguments("power", 48)]
    [Arguments("ARROW_DAMAGE", 48)]
    [Arguments("Infinity", 51)]
    [Arguments("sharpness", 16)]
    [Arguments("bane of arthropods", 18)]
    [Arguments("34", 34)]
    public async Task An_enchantment_is_read_by_PGMs_name_the_Bukkit_name_or_the_number(string name, int id)
        => await Assert.That(Enchantments.IdOf(name)).IsEqualTo(id);

    [Test]
    public async Task A_name_neither_knows_is_no_enchantment()
        => await Assert.That(Enchantments.IdOf("vorpal")).IsNull();
}
