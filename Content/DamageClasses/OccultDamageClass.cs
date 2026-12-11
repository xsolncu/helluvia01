#nullable enable
using Terraria.Localization;
using Terraria.ModLoader;

namespace helluvia01.Content.DamageClasses
{
    /// Универсальный оккультный класс урона, объединяющий все четыре архетипа.
    /// Наследует только Generic-бонусы, чтобы классовые модификаторы не дублировались при слиянии.
    public sealed class OccultDamageClass : DamageClass
    {
        public override LocalizedText DisplayName =>
            Language.GetOrRegister("Mods.helluvia01.DamageClasses.OccultDamageClass.DisplayName", () => "occult damage");

        public override StatInheritanceData GetModifierInheritance(DamageClass damageClass)
        {
            if (damageClass == DamageClass.Generic)
                return StatInheritanceData.Full;

            return StatInheritanceData.None;
        }

        public override bool GetEffectInheritance(DamageClass damageClass)
        {
            return false;
        }

        public override bool UseStandardCritCalcs => true;
    }
}