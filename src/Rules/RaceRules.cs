namespace KenshiPatchesAndFixesMeitou.Rules;

/// <summary>
/// The six race rules: the races the base game keeps out of the Hive RACE_GROUP (the South Hive's three races, the Deadhive Prince and the Hive
/// Queen) gain the dialogue race filter entries of their western Hive counterpart. A race filter matches a race when it names it or a race of
/// its RACE_GROUP, so a line naming Hive Prince already reaches every western hiver, but none of these (docs/game/dialogue.md, "Line check").
/// Unofficial Patches and Shidan add them line by line; on the base game each rule makes exactly the edits of theirs it replaces and nothing
/// more: every dialogue where the source mods left the race out on purpose is excluded (the lists below, found by diffing the rules' reach,
/// on the base game with the mods' other edits merged, against the mods' edits). The exclusions are per rule, because the mods give one line one of these races and not
/// another. A few more name lines of other Workshop mods (<see cref="OtherMod"/>) found on a player's load order.
/// </summary>
public static class RaceRules
{
    #region Races

    /// <summary>
    /// Hive Prince (the western Hive's).
    /// </summary>
    const string HivePrince = "5346-stick_people.mod";

    /// <summary>
    /// Hive Soldier Drone (the western Hive's).
    /// </summary>
    const string HiveSoldier = "18961-gamedata.base";

    /// <summary>
    /// Hive Worker Drone (the western Hive's).
    /// </summary>
    const string HiveWorker = "18960-gamedata.base";

    /// <summary>
    /// Hive Prince South Hive.
    /// </summary>
    const string SouthPrince = "57770-Newwworld.mod";

    /// <summary>
    /// Hive Soldier Drone South Hive.
    /// </summary>
    const string SouthSoldier = "57771-Newwworld.mod";

    /// <summary>
    /// Hive Worker Drone South Hive.
    /// </summary>
    const string SouthWorker = "57772-Newwworld.mod";

    /// <summary>
    /// Deadhive Prince.
    /// </summary>
    const string DeadhivePrince = "18915-small_changes_otto.mod";

    /// <summary>
    /// Hive Queen.
    /// </summary>
    const string HiveQueen = "57335-Newwworld.mod";

    /// <summary>
    /// The <c>my race</c> filter: who says the line.
    /// </summary>
    const string MyRace = "my race";

    /// <summary>
    /// The <c>target race</c> filter: who the line is said to.
    /// </summary>
    const string TargetRace = "target race";

    #endregion

    #region Exclusion groups

    /// <summary>
    /// A recruitment dialogue: hiring is for western hivers, as the source mods keep it.
    /// </summary>
    const string Recruit = "recruitment";

    /// <summary>
    /// A prisoner or caged character asking for help.
    /// </summary>
    const string Prison = "prison";

    /// <summary>
    /// Another dialogue the source mods left out (bar and gang fights, Shek and skeleton remarks, biome lore, the Southern Hive's own lines).
    /// </summary>
    const string Other = "left out by the mods";

    /// <summary>
    /// A line where UPK or Shidan add a rule's race themselves with a chosen set of races: their own edits there stay explicit.
    /// </summary>
    const string OwnEdits = "the source mods' own edits stay";

    /// <summary>
    /// A line another Workshop mod adds that is not something a hiver says or hears in passing: a reply the player picks, or an empty speaker gate
    /// whose race list that mod chose (it names the South Hive races and leaves the Deadhive Prince out, or names Hive Prince among a few races of
    /// its choosing). These records exist only when that mod is loaded; on the base game the exclusion does nothing.
    /// </summary>
    public const string OtherMod = "another mod's choice or speaker gate";


    /// <summary>
    /// The recruitment dialogues every <c>my race</c> rule of a prince leaves alone.
    /// </summary>
    static readonly Exclusion[] PrinceHiring =
    [
        new("1369-gamedata.base", ExclusionScope.Tree, "hire me 700", Recruit),
        new("1738-gamedata.base", ExclusionScope.Tree, "hire me 2500", Recruit),
        new("1745-gamedata.base", ExclusionScope.Tree, "hire me 5000", Recruit),
        new("1753-gamedata.base", ExclusionScope.Tree, "hire doctor 2500", Recruit),
        new("50524-Dialogue.mod", ExclusionScope.Tree, "Tech hunter recruit 700", Recruit),
        new("53444-Dialogue.mod", ExclusionScope.Tree, "Hire me gunner", Recruit),
    ];

    /// <summary>
    /// The dialogues every <c>target race</c> rule of a prince or the Queen leaves alone.
    /// </summary>
    static readonly Exclusion[] TargetCommon =
    [
        new("1738-gamedata.base", ExclusionScope.Tree, "hire me 2500", Recruit),
        new("12147-Dialogue (10).mod", ExclusionScope.Tree, "Stealing from Shek", Other),
        new("49219-Dialogue.mod", ExclusionScope.Tree, "Bar thug swamp", Other),
        new("49278-Dialogue.mod", ExclusionScope.Tree, "Gang fights swamper", Other),
    ];

    /// <summary>
    /// Empty speaker lines every <c>my race</c> rule of a prince leaves alone (each picks who speaks the line under it; the lines under them name
    /// no Hive Prince, so only the line itself is excluded): Surgical Limb Removal's gate, whose race list that mod chose (Greenlander, Scorchlander,
    /// Shek, Hive Prince); and the base game's Misc biome entry gate, which Dialogue Expanded also lists (without changing its races), where UPK
    /// and Shidan add the South Hive Prince and Shidan the Deadhive Prince themselves, so those explicit edits make the entries, not the rules.
    /// </summary>
    static readonly Exclusion[] PrinceSpeakerGates =
    [
        new("96962-Dialogue.mod", ExclusionScope.Line, "Misc biome entry: the empty speaker line before \"...\" (UPK and Shidan add the South Hive "
            + "Prince, Shidan the Deadhive Prince; Dialogue Expanded lists the line but keeps the base races)", OwnEdits),
        new("5007563-Surgical Limb Removal.mod", ExclusionScope.Line, "Surgical Limb Removal: one empty speaker line in its limb removal "
            + "dialogue (that mod lists its own races there)", OtherMod),
    ];

    #endregion

    #region Rules

    /// <summary>
    /// Every rule, in the order the late pass runs them and the Mods page lists them.
    /// </summary>
    public static readonly IReadOnlyList<RaceRule> All =
    [
        new("SouthHivePrinceMyRace", "South Hive Prince says western Hive Prince lines", [MyRace],
            [new(HivePrince, "Hive Prince", SouthPrince, "Hive Prince South Hive")],
            [
                .. PrinceHiring,
                new("47089-Dialogue.mod", ExclusionScope.Tree, "biome vain: \"Hive territory. It's been a while since I left...\"", Other),
                new("64944-Dialogue.mod", ExclusionScope.Tree, "biome vain: \"So, uh, you know we gotta get one of them lanterns...\"", Other),
                new("65089-Dialogue.mod", ExclusionScope.Tree, "biome vain: \"... Great. Vain.\"", Other),
                new("47084-Dialogue.mod", ExclusionScope.Line, "biome vain: an empty line UPK gives Hive Prince alone", OwnEdits),
                .. PrinceSpeakerGates,
            ],
            "Adds Hive Prince South Hive to every 'my race' filter that names Hive Prince, so South Hive princes speak the lines western princes do."),
        new("SouthHivePrinceTargetRace", "Lines said to a Hive Prince reach the South Hive Prince", [TargetRace],
            [new(HivePrince, "Hive Prince", SouthPrince, "Hive Prince South Hive")],
            [.. TargetCommon],
            "Adds Hive Prince South Hive to every 'target race' filter that names Hive Prince, so lines said to western princes are said to "
            + "South Hive princes too."),
        new("DeadhivePrinceMyRace", "Deadhive Prince says western Hive Prince lines", [MyRace],
            [new(HivePrince, "Hive Prince", DeadhivePrince, "Deadhive Prince")],
            [
                .. PrinceHiring,
                new("12977-Dialogue (11) (2).mod", ExclusionScope.Tree, "Imprisoned merc: \"/FUCK/! You got a plan?\"", Prison),
                new("13341-Escapes.mod", ExclusionScope.Tree, "Imprisoned merc asking for help: \"You! You've gotta get me out of here!\"", Prison),
                new("13367-Escapes.mod", ExclusionScope.Tree, "Imprisoned merc asking for help: \"Help me... take me with you...\"", Prison),
                new("5712-Escapes.mod", ExclusionScope.Tree, "Caged neighbour pt 1: \"*cough*\"", Prison),
                new("5404-Escapes.mod", ExclusionScope.Line, "Cannibal neighbour picking pt3: \"Nice one!\" (UPK adds Hive Prince and South Hive "
                    + "Prince only)", Prison),
                new("42100-rebirth.mod", ExclusionScope.Tree, "biome cower", Other),
                new("42130-rebirth.mod", ExclusionScope.Tree, "biome obedience", Other),
                new("47081-Dialogue.mod", ExclusionScope.Tree, "biome vain", Other),
                new("62120-Dialogue.mod", ExclusionScope.Tree, "Bar patrons random faction comment on world state", Other),
                new("1535297-DialoguePlus.mod", ExclusionScope.Tree, "DialoguePlus, mongrel bar chatter (fogmen): an empty hiver speaker gate before "
                    + "\"No... just madness could not make us like that.\"", OtherMod),
                new("1535308-DialoguePlus.mod", ExclusionScope.Tree, "DialoguePlus, mongrel bar chatter (fogmen): an empty hiver speaker gate before "
                    + "\"Hey... If they're parasites, is it safe for me to be out here?\"", OtherMod),
                new("1535327-DialoguePlus.mod", ExclusionScope.Tree, "DialoguePlus, mongrel bar chatter (fogmen): an empty hiver speaker gate before "
                    + "\"Hey...\"", OtherMod),
                new("2760504-DialoguePlus.mod", ExclusionScope.Tree, "DialoguePlus, feral hiver story: an empty hiver speaker gate before "
                    + "\"H-hey... That's just a story, right?\"", OtherMod),
                new("2760596-DialoguePlus.mod", ExclusionScope.Tree, "DialoguePlus, lost limbs talk: an empty hiver speaker gate before "
                    + "\"Hive economy parts are cheap, you never know!\"", OtherMod),
                new("2760675-DialoguePlus.mod", ExclusionScope.Tree, "DialoguePlus, hive memories talk: an empty hiver speaker gate before "
                    + "\"Don't worry. I understand that, /BROTHER/.\"", OtherMod),
                .. PrinceSpeakerGates,
            ],
            "Adds Deadhive Prince to every 'my race' filter that names Hive Prince, so Deadhive princes speak the lines western princes do."),
        new("DeadhivePrinceTargetRace", "Lines said to a Hive Prince reach the Deadhive Prince", [TargetRace],
            [new(HivePrince, "Hive Prince", DeadhivePrince, "Deadhive Prince")],
            [
                .. TargetCommon,
                new("42275-gamedata.base", ExclusionScope.Tree, "\"stick insect\"", Other),
                new("43635-Dialogue.mod", ExclusionScope.Tree, "\"bug man\"", Other),
                new("55477-Dialogue.mod", ExclusionScope.Tree, "Skeleton town oneliners: \"What.. is... that? A human? A green human?\"", Other),
            ],
            "Adds Deadhive Prince to every 'target race' filter that names Hive Prince, so lines said to western princes are said to Deadhive "
            + "princes too."),
        new("HiveQueenTargetRace", "Lines said to a Hive Prince reach the Hive Queen", [TargetRace],
            [new(HivePrince, "Hive Prince", HiveQueen, "Hive Queen")],
            [
                .. TargetCommon,
                new("49129-Dialogue.mod", ExclusionScope.Tree, "Miu recruit", Recruit),
                new("11525-Dialogue (10).mod", ExclusionScope.Tree, "Shek Warrior Foreigner reactions: \"What's this? A /FLATSKIN/ that fights?\"", Other),
                new("42312-rebirth.mod", ExclusionScope.Tree, "\"How do you walk on those stupid sticks?\"", Other),
                new("43342-rebirth.mod", ExclusionScope.Tree, "\"Hive\"", Other),
                new("47522-Dialogue.mod", ExclusionScope.Tree, "Shek picking fight: \"Look at the outsiders...\"", Other),
                new("47527-Dialogue.mod", ExclusionScope.Tree, "Shek picking fight: \"The /FLATSKIN/ comes armed...\"", Other),
                new("47528-Dialogue.mod", ExclusionScope.Tree, "Shek picking fight: \"/BATTLECRY/! CHARGE!\"", Other),
                new("50785-Dialogue.mod", ExclusionScope.Tree, "Pia healing other", Other),
                new("55285-Dialogue.mod", ExclusionScope.Tree, "Wise one robot", Other),
                new("55310-Dialogue.mod", ExclusionScope.Tree, "Skeleton town oneliners", Other),
                new("55549-Dialogue.mod", ExclusionScope.Tree, "Depressed One Skeleton", Other),
                new("56051-Dialogue.mod", ExclusionScope.Tree, "Southern hive get up", Other),
                new("56057-Dialogue.mod", ExclusionScope.Tree, "Hiver southern attack no-hives", Other),
                new("56184-Dialogue.mod", ExclusionScope.Tree, "Southern hiver generic assault", Other),
                new("56936-Dialogue.mod", ExclusionScope.Tree, "crumble jon being healed", Other),
                new("57328-Dialogue.mod", ExclusionScope.Tree, "Cannibal talk to diplomat: \"UG?... GRUGHHHHH!\"", Other),
                new("57345-Dialogue.mod", ExclusionScope.Tree, "Cannibal talk to diplomat: \"They prod at your bones and snort...\"", Other),
                new("57347-Dialogue.mod", ExclusionScope.Tree, "Cannibal talk to diplomat: \"[They prod at your squishy bits...]\"", Other),
                new("62475-Dialogue.mod", ExclusionScope.Line, "Ronin spots player town: \"...\" (UPK and Shidan add Hive Prince, not the Queen)", OwnEdits),
                new("62477-Dialogue.mod", ExclusionScope.Line, "Ronin spots player town: \"Back to work...\" (likewise)", OwnEdits),
            ],
            "Adds Hive Queen to every 'target race' filter that names Hive Prince, so lines said to western princes are said to the Queen too."),
        new("SouthHiveDrones", "South Hive drones say and hear western drone lines", [MyRace, TargetRace],
            [
                new(HiveSoldier, "Hive Soldier Drone", SouthSoldier, "Hive Soldier Drone South Hive"),
                new(HiveWorker, "Hive Worker Drone", SouthWorker, "Hive Worker Drone South Hive"),
            ],
            [
                new("53327-Dialogue.mod", ExclusionScope.Tree, "Hire me Farmer", Recruit),
                new("53444-Dialogue.mod", ExclusionScope.Tree, "Hire me gunner", Recruit),
                new("42205-rebirth.mod", ExclusionScope.Tree, "animal garru see neutral", Other),
                new("42312-rebirth.mod", ExclusionScope.Tree, "\"How do you walk on those stupid sticks?\"", Other),
                new("43370-rebirth.mod", ExclusionScope.Tree, "Hiver sees ronin (western hive)", Other),
                new("47084-Dialogue.mod", ExclusionScope.Line, "biome vain: an empty line (the lines under it are changed)", Other),
                new("47089-Dialogue.mod", ExclusionScope.Tree, "biome vain: \"Hive territory. It's been a while since I left...\"", Other),
                new("51131-RecruitPrisoners.mod", ExclusionScope.Line, "RecruitPrisoners: the reply \"Western Hive\", a choice of hive", OtherMod),
            ],
            "Adds Hive Soldier Drone South Hive and Hive Worker Drone South Hive to every 'my race' and 'target race' filter that names the "
            + "western soldier or worker drone."),
    ];

    #endregion
}
