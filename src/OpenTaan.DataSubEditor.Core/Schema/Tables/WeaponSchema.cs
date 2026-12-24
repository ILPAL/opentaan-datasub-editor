using static OpenTaan.DataSubEditor.Core.Schema.Tables.FieldFactory;

namespace OpenTaan.DataSubEditor.Core.Schema.Tables;

/// <summary><c>data05.0m</c>: the weapons, how they fire and what their missiles do.</summary>
internal static class WeaponSchema
{
    public const string Category = "category";

    private const string Leftover = "The client's table has leftover memory here on shots without a perfect shot.";

    public static readonly ElementDef Bonus = new(
        "Bonus",
        "Bonus condition",
        U8("type", "Condition type", "When the shot does more damage.", choices: [new("0", "Own HP low"), new("1", "Target stunned")]),
        F32("param1", "Threshold", "For type 0, the HP of the shooter at which the condition holds, and below. Type 1 does not use it."),
        F32("param2", "Second parameter", Unused),
        F32("multiplier", "Damage multiplier", "What the damage is multiplied by when the condition holds.", initial: "1"))
    {
        ClassName = "BonusCondition",
        Summary = ["type", "param1", "multiplier"],
    };

    public static readonly ElementDef Fire = new(
        "Fire",
        "Missile fire",
        U8("field08", "Shot", "The shot it belongs to: 0, 1 or 2. It must be the shot it stands under, or it is not fired."),
        U8("commandType", "Missile number", "Tells the missiles of the weapon apart, so each needs its own."),
        U8("missileTypeId", "Missile type", "The id of a missile type of this weapon."),
        U32("field0C", "Fires after", "How long after the start of the shot it is fired, in milliseconds.", initial: "700"),
        F32("field10", "Added angle", "Added to the angle of the shot, in radians."),
        F32("field14", "Added power", "Added to the speed of the shot."),
        F32("field18", "Added gravity", "Added to the pull on the missile."),
        U8("field1C", "Camera order", "Which missile the camera follows when several fly: the one with the lowest number.", initial: "10"),
        F32("field20", "Wave start", "Where in its wave the missile starts, in radians. Only wave, wavey and rotate trajectories use it."),
        F32("field24", "Added wave size", "Makes the wave larger by this part of it: 0.5 is half as large again. Only wave, wavey and rotate trajectories use it."))
    {
        ClassName = "MissileFire",
        Summary = ["commandType", "missileTypeId", "field0C"],
        Hint = "One missile a shot fires.",
    };

    public static readonly ElementDef Shot = new(
        "Shot",
        "Shot",
        U8("field50", "Animation", "How the character moves when it fires the shot.", choices:
        [
            new("6", "Throw 1"),
            new("7", "Throw 2"),
            new("8", "Throw 3"),
            new("9", "Fire 1"),
            new("10", "Fire 2"),
            new("11", "Fire 3"),
            new("12", "Draw 1"),
            new("13", "Draw 2"),
            new("14", "Draw 3"),
        ]),
        U32("fireAccumCost", "Delay", "The delay of the shot. The client adds it up and never uses the sum.", initial: "100"),
        U8("field60", "Power from", $"The least power of the shot. {Unused}"),
        U8("field63", "Power to", $"The most power of the shot. {Unused}", initial: "100"),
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
        U8("type", "Effect type", "What the effect does. The client ignores any other type.", choices: [new("0", "Slow"), new("1", "Stun"), new("2", "Poison")]),
        F32("param1", "Strength", "Slow: what the walking distance is multiplied by, so 0.5 is half and 0 is no walking. Poison: the HP lost each turn, 25 at most; the client takes it only from the enemies of a mission. Stun: only changes the picture, by whether it is 0."),
        F32("param2", "Second parameter", Unused),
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

    public static readonly ElementDef TimeRatio = new("TimeRatio", "Damage by flight time", U8("type", "Curve type", "How the damage gets from one point to the next.", choices: [new("0", "At once"), new("1", "Gradually")]), new ListPart(RatioPoint))
    {
        ClassName = "TimeDamageRatio",
        Hint = "How the damage changes with the time the missile flies.",
    };

    public static readonly ElementDef Missile = new(
        "MissileType",
        "Missile type",
        U8("id", "Missile type id", "The missile fires of this weapon name it by this id."),
        Text("trajectory", "Trajectory", "curve, wave, wavey or rotate. The client takes anything else as curve."),
        F32("field10", "Waves a second", "How fast a wave, wavey or rotate trajectory swings or turns."),
        F32("field14", "Wave size", "How far a wave, wavey or rotate trajectory leaves its curve."),
        F32("field18", "Flight speed", "How fast the missile flies along its trajectory: 2 is twice as fast.", initial: "1"),
        U8("field1C", "Guided", "Whether the missile is a guided one without the item for it.", choices: YesNo),
        I32("duration", "Explosion time", "How long the explosion lasts, in milliseconds.", initial: "2000"),
        I32("baseDamage", "Base damage", "The damage everything else is worked out from."),
        I32("blastWidth", "Blast width", initial: "256"),
        I32("blastHeight", "Blast height", initial: "256"),
        I32("blastOffsetX", "Blast offset X", initial: "128"),
        I32("blastOffsetY", "Blast offset Y", initial: "128"),
        U32("field38", "Damage time", Unused),
        Text("folder", "Folder", "The weapon's folder of resources."),
        Text("missile", "Missile picture"),
        Text("explosion", "Explosion"),
        Text("blastMask", "Blast mask", "The picture of the hole the blast makes. It also weakens the damage away from the middle."),
        Text("maskAttribute", "Mask attribute"),
        Text("fireEffect", "Fire sound", Unused),
        Text("explosionSound", "Explosion sound"),
        U32("field58", "Camera shake time", "How long the explosion shakes the camera, in milliseconds.", initial: "500"),
        F32("field5C", "Camera shake power", "How hard the explosion shakes the camera.", initial: "6"),
        U32("field60", "Camera stay time", "How long the camera stays on the explosion, in milliseconds.", initial: "500"),
        U32("impactDelay", "Blast delay", "The wait after the missile hits before the blast does its damage and clears the ground, in milliseconds."),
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
        U8(Category, "Category", "What kind of weapon it is. The window to choose a weapon offers only 0 and 1.", choices:
        [
            new("0", "Normal"),
            new("1", "Random"),
            new("2", "Boss"),
            new("3", "Item weapon"),
        ]),
        U32("field14", "Maximum HP", Unused, initial: "1000"),
        F32("field18", "Damage taken", "What the damage to a character who holds the weapon is multiplied by, so a lower number is a better defence.", initial: "1"),
        U32("field1C", "Move distance", "How far the character can walk in a turn.", initial: "5000"),
        F32("field20", "Gravity", "The pull on the weapon's missiles.", initial: "800"),
        F32("field24", "Full power", "The speed of a shot at full power.", initial: "2000"),
        U32("field28", "Lowest angle", "The lowest angle the weapon fires at, in degrees."),
        U32("field2C", "Highest angle", "The highest angle the weapon fires at, in degrees.", initial: "90"),
        I32("optionGateMin", "Best angle from", "Options that need the best angle count from here."),
        I32("optionGateMax", "Best angle to", "Options that need the best angle count up to here."),
        F32("field38", "Wind", "How much the wind moves the weapon's missiles: 0 is not at all.", initial: "1"),
        U16("field3C", "Maximum energy", Unused, initial: "100"),
        U16("weaponDelay", "Energy", "The energy a hit gives. The one who is hit gets from half of it to three times it, more for more damage. The one who fired gets up to half of it.", initial: "10"),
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
        Description = "Weapons: damage, blast size, angles, energy and sounds.",
        Root = new ElementDef("WeaponTable", "Weapons", new InlinePart(Weapons)),
        Views = [Missile, Weapon, Shot, Fire, Bonus, Effect, RatioPoint],
        Validate = TableRules.Weapons,
    };
}
