using static OpenTaan.DataSubEditor.Core.Schema.Tables.FieldFactory;

namespace OpenTaan.DataSubEditor.Core.Schema.Tables;

/// <summary><c>data05.0m</c>: the weapons, how they fire and what their missiles do.</summary>
internal static class WeaponSchema
{
    private const string Leftover = "The client's table has leftover memory here on shots without a perfect shot.";

    public static readonly ElementDef Bonus = new(
        "Bonus",
        "Bonus condition",
        U8("type", "Condition type"),
        F32("param1", "Threshold", "What the condition compares with, such as a distance."),
        F32("param2", "Second parameter"),
        F32("multiplier", "Damage multiplier", "What the damage is multiplied by when the condition holds.", initial: "1"))
    {
        ClassName = "BonusCondition",
        Summary = ["type", "param1", "multiplier"],
    };

    public static readonly ElementDef Fire = new(
        "Fire",
        "Missile fire",
        U8("field08"),
        U8("commandType", "Command type", "The step of firing it belongs to."),
        U8("missileTypeId", "Missile type", "The id of a missile type of this weapon."),
        U32("field0C", initial: "700"),
        F32("field10"),
        F32("field14"),
        F32("field18"),
        U8("field1C"),
        F32("field20"),
        F32("field24"))
    {
        ClassName = "MissileFire",
        Summary = ["commandType", "missileTypeId", "field0C"],
        Hint = "One missile a shot fires.",
    };

    public static readonly ElementDef Shot = new(
        "Shot",
        "Shot",
        U8("field50"),
        U32("fireAccumCost", "Fire cost", "Added to the count of what the weapon has fired."),
        U8("field60"),
        U8("field63"),
        U8("perfectShotEnabled", "Perfect shot", "Whether the shot can be a perfect one.", choices: YesNo),
        F32("perfectShotScale", "Perfect shot scale", $"What a perfect shot multiplies the damage by. {Leftover}"),
        U8("perfectShotPowerMin", "Perfect shot from", $"The least power of a perfect shot. {Leftover}"),
        U8("perfectShotPowerMax", "Perfect shot to", $"The most power of a perfect shot. {Leftover}"),
        Text("sound", "Sound"),
        new ListPart(Fire))
    {
        TitleField = "sound",
        Summary = ["sound", "fireAccumCost"],
        Hint = "One of the weapon's three ways to fire, in the order the client numbers them.",
    };

    public static readonly ElementDef Effect = new(
        "Effect",
        "Weapon effect",
        U8("type", "Effect type"),
        F32("param1", "First parameter"),
        F32("param2", "Second parameter"),
        U16("turns", "Turns", "How many turns it lasts."),
        U16("ownTurns", "Own turns", "How many of the character's own turns it lasts."))
    {
        ClassName = "WeaponEffect",
        Summary = ["type", "param1", "turns", "ownTurns"],
        Hint = "What the missile does to a character it hits, besides damage.",
    };

    public static readonly ElementDef RatioPoint = new(
        "Point",
        "Point",
        F32("ratio", "Damage ratio", "What the damage is multiplied by at that time.", initial: "1"),
        F32("time", "Time", "Seconds of flight."))
    {
        Plural = "Flight time points",
        Summary = ["time", "ratio"],
    };

    public static readonly ElementDef TimeRatio = new("TimeRatio", "Damage by flight time", U8("type", "Curve type"), new ListPart(RatioPoint))
    {
        ClassName = "TimeDamageRatio",
        Hint = "How the damage changes with the time the missile flies.",
    };

    public static readonly ElementDef Missile = new(
        "MissileType",
        "Missile type",
        U8("id", "Missile type id", "The missile fires of this weapon name it by this id."),
        Text("trajectory", "Trajectory", "curve, wave or rotate in the client's table."),
        F32("field10"),
        F32("field14"),
        F32("field18", initial: "1"),
        U8("field1C"),
        I32("duration", "Duration", "How long the missile lasts, in milliseconds.", initial: "2000"),
        I32("baseDamage", "Base damage", "The damage everything else is worked out from."),
        I32("blastWidth", "Blast width", initial: "256"),
        I32("blastHeight", "Blast height", initial: "256"),
        I32("blastOffsetX", "Blast offset X", initial: "128"),
        I32("blastOffsetY", "Blast offset Y", initial: "128"),
        U32("field38"),
        Text("folder", "Folder", "The weapon's folder of resources."),
        Text("missile", "Missile picture"),
        Text("explosion", "Explosion"),
        Text("blastMask", "Blast mask", "The picture of the hole the blast makes. It also weakens the damage away from the middle."),
        Text("maskAttribute", "Mask attribute"),
        Text("fireEffect", "Fire effect"),
        Text("explosionSound", "Explosion sound"),
        U32("field58"),
        F32("field5C"),
        U32("field60"),
        U32("impactDelay", "Impact delay", "The wait after it hits, in milliseconds."),
        Text("flySound", "Flying sound"),
        new OptionalPart(Effect),
        new OptionalPart(TimeRatio))
    {
        ClassName = "MissileType",
        IdField = "id",
        TitleField = "missile",
        Summary = ["baseDamage", "blastWidth", "blastHeight", "trajectory"],
        Unique = UniqueScope.Parent,
        Hint = "A missile of the weapon: its damage, its blast and how it looks.",
    };

    public static readonly ElementDef Weapon = new(
        "Weapon",
        "Weapon",
        Text("name", "Name"),
        Text("resource", "Resource"),
        U16("id", "Weapon id"),
        U8("category", "Category", "0 on ordinary weapons."),
        U32("field14", initial: "1000"),
        F32("field18", initial: "1"),
        U32("field1C"),
        F32("field20", initial: "800"),
        F32("field24", initial: "2000"),
        U32("field28", hint: "Its meaning is not confirmed. It looks like the lowest angle the weapon fires at."),
        U32("field2C", hint: "Its meaning is not confirmed. It looks like the highest angle the weapon fires at."),
        I32("optionGateMin", "Best angle from", "Options that need the best angle count from here."),
        I32("optionGateMax", "Best angle to", "Options that need the best angle count up to here."),
        F32("field38", initial: "1"),
        U16("field3C", initial: "100"),
        U16("weaponDelay", "Delay", "The delay firing adds to the character's next turn.", initial: "10"),
        F32("selfHitScale", "Self damage scale", "What the damage is multiplied by when the shot hits its own shooter.", initial: "1"),
        new ListPart(Bonus),
        new RepeatPart(Shot, 3),
        new ListPart(Missile))
    {
        ClassName = "WeaponConfig",
        MapKey = Key(FieldType.U16, "The table files the weapon under this key instead of its id."),
        IdField = "id",
        TitleField = "name",
        Summary = ["name", "resource", "weaponDelay"],
        Unique = UniqueScope.Table,
    };

    public static readonly ElementDef Weapons = new("Weapons", "Weapons", new ListPart(Weapon)) { IsSection = true };

    public static readonly TableDef Table = new()
    {
        FileName = "data05.0m",
        Title = "Weapons",
        Description = "Weapons: damage, blast size, angles, delays and sounds.",
        Root = new ElementDef("WeaponTable", "Weapons", new InlinePart(Weapons)),
        Views = [Missile, Weapon, Shot, Fire, Bonus, Effect, RatioPoint],
        Validate = TableRules.Weapons,
    };
}
