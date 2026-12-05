using System.Text.Json.Serialization;

namespace RymoraLandOfHeroes.Core.Hero;

[JsonConverter(typeof(JsonStringEnumConverter<EquipmentSlot>))]
public enum EquipmentSlot
{
    None,
    MainHand,
    Offhand,
    Head,
    Neck,
    Chest,
    Wrist,
    Hand,
    FingerLeft,
    FingerRight,
    Waist,
    Feet,
    Extra,
    Finger
}
