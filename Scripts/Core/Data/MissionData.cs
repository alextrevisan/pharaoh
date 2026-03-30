namespace pharaoh.Scripts.Core.Data;

public record CampaignDef(int Id, string Name, string Description, int[] MissionIds);
public record MissionDef(int Id, string Name, string Subtitle, string Year, string Description);

/// <summary>
/// Hardcoded mission and campaign definitions mirroring the original Pharaoh + Cleopatra data.
/// Source: Akhenaten mission enums (src/game/mission.h).
/// 38 Pharaoh missions (IDs 0–37) + 15 Cleopatra missions (IDs 38–52).
/// </summary>
public static class MissionData
{
    public static readonly MissionDef[] Missions =
    [
        // Predynastic
        new(0,  "Nubt (Naqada)",            "A Village Is Born",          "3500 BC",
            ""),
        new(1,  "Thinis",                   "City of the First Pharaohs", "3200 BC",
            "Your family consolidates power as the first great cities of Egypt take shape."),
        new(2,  "Perwadjyt (Buto)",         "Delta Kingdom",              "3100 BC",
            "Your family governs the fertile delta lands and secures Egypt's northern frontier."),
        // Archaic
        new(3,  "Nekhen (Hierkonpolis)",    "Ancient Capital",            "3000 BC",
            "The ancestral seat of the Pharaohs challenges your family to prove its worth."),
        new(4,  "Men-nefer (Memphis)",      "Gateway to the Two Lands",   "2950 BC",
            "At the junction of Upper and Lower Egypt your family must unite a divided kingdom."),
        new(5,  "Timna",                    "Mines of the Sinai",         "2900 BC",
            "Deep in the Sinai wilderness your family must build a mining settlement."),
        new(6,  "Behdet (Apollinopolis)",   "City of the Falcon",         "2850 BC",
            "The sacred city of Horus demands a great temple and a prosperous people."),
        new(7,  "Abedju (Abydos)",          "City of Osiris",             "2800 BC",
            "Egypt's holiest city must be made worthy of the god of the dead."),
        // Old Kingdom
        new(8,  "Selima Oasis",             "Oasis of the Western Desert","2700 BC",
            "A remote oasis settlement must survive the harsh conditions of the western desert."),
        new(9,  "Abu (Elephantine)",        "Island at the Cataract",     "2650 BC",
            "At the first cataract of the Nile your family controls trade with Nubia."),
        new(10, "Saqqara",                  "Necropolis of Memphis",      "2600 BC",
            "The great necropolis near Memphis demands monuments worthy of the Pharaoh."),
        new(11, "Serabit Khadim",           "Turquoise Mines",            "2550 BC",
            "Precious turquoise must be extracted from the forbidding mountains of the Sinai."),
        new(12, "Meidum",                   "First True Pyramid",         "2500 BC",
            "The first attempt at a true pyramid tests your family's engineering mastery."),
        new(13, "Buhen",                    "Fortress of Nubia",          "2450 BC",
            "Deep in Nubian territory your family must build and defend a great fortress."),
        new(14, "South Dashur",             "Bent Pyramid",               "2400 BC",
            "The famous bent pyramid rises from the desert as your family's legacy grows."),
        new(15, "North Dashur",             "Red Pyramid",                "2380 BC",
            "Egypt's first successful true pyramid demands all your family's resources."),
        new(16, "Iunet",                    "City of Hathor",             "2350 BC",
            "The goddess Hathor demands a magnificent temple in her sacred city."),
        new(17, "On",                       "City of the Sun God",        "2300 BC",
            "Ra's great city must shine as a beacon of civilization throughout Egypt."),
        new(18, "Rostja",                   "Gateway to the East",        "2250 BC",
            "A frontier city controls the vital trade routes to the eastern lands."),
        new(19, "Bahariya Oasis",           "Western Oasis",              "2200 BC",
            "A remote western oasis must be transformed into a thriving settlement."),
        new(20, "Djedu",                    "City of Osiris in the Delta", "2150 BC",
            "The sacred delta city demands great monuments to the lord of the dead."),
        new(21, "Dakhla Oasis",             "Oasis of the South",         "2100 BC",
            "The southern oasis offers fertile land but isolation from the Nile's bounty."),
        new(22, "Dunqul Oasis",             "Far Southern Outpost",       "2050 BC",
            "Egypt's most remote settlement tests your family's determination to the limit."),
        // Middle Kingdom
        new(23, "Thinis",                   "Restoration",                "2000 BC",
            "Egypt reunifies and your family rises again to lead a restored civilization."),
        new(24, "Waset",                    "City of Amun",               "1980 BC",
            "Thebes rises as Egypt's spiritual capital under your family's enlightened rule."),
        new(25, "Kebet",                    "Southern Gateway",           "1960 BC",
            "A southern city guards Egypt's border and the routes to Punt."),
        new(26, "Menat Khufu",              "Pyramid Estates",            "1940 BC",
            "Near the great pyramid estates your family must build a prosperous city."),
        new(27, "Itjtawy",                  "Capital of the Middle Kingdom","1920 BC",
            "The new capital must be worthy of Egypt's restored greatness."),
        new(28, "Iken",                     "Fortress of the Second Cataract","1900 BC",
            "A powerful fortress secures Egypt's southern frontier against Nubian threats."),
        new(29, "Sawu",                     "City of the Scorpion",       "1880 BC",
            "A desert city built around precious resources demands careful management."),
        new(30, "Heh",                      "City of Eternity",           "1860 BC",
            "Your family builds a city meant to last forever in the heart of Egypt."),
        new(31, "Bubastis",                 "City of Bastet",             "1840 BC",
            "The sacred city of the cat goddess demands great festivals and fine monuments."),
        // New Kingdom
        new(32, "Khmun",                    "City of Eight Gods",         "1550 BC",
            "The ancient city of the Ogdoad must be restored to its former glory."),
        new(33, "Sauty",                    "Lion City",                  "1530 BC",
            "A proud city in Middle Egypt challenges your family to new heights."),
        new(34, "Byblos",                   "Gateway to Canaan",          "1510 BC",
            "Egypt's foothold in the Levant must be maintained against growing threats."),
        new(35, "Baki",                     "Gold of the Desert",         "1490 BC",
            "Desert gold mines fuel Egypt's imperial ambitions."),
        new(36, "Rowarty",                  "Fortress City",              "1470 BC",
            "A frontier fortress city secures Egypt's Asian empire."),
        new(37, "Hetepsenusret",            "City of Rest",               "1450 BC",
            "Your family's Pharaoh dynasty culminates in a city of enduring peace and splendour."),
        // Cleopatra — Valley of the Kings
        new(38, "Valley of the Kings (Thutmose)", "Tomb of the Warrior King", "1400 BC",
            "Prepare a great tomb for the warrior Pharaoh Thutmose in the Valley of the Kings."),
        new(39, "Valley of the Kings (Tut)",      "The Boy King's Tomb",      "1330 BC",
            "Build the final resting place for the young Pharaoh Tutankhamun."),
        new(40, "Valley of the Kings (Seti)",      "Tomb of Seti the Great",   "1290 BC",
            "The magnificent tomb of Seti I must surpass all others in the Valley."),
        // Cleopatra — Ancient Conquerors
        new(41, "Sumur",                    "City of the Levant",         "1275 BC",
            "An Egyptian city in the heart of the Levant must survive and thrive."),
        new(42, "Qadesh",                   "Battle City",                "1274 BC",
            "Near the great battle of Qadesh your city must support Egypt's armies."),
        new(43, "Abu Simbel",               "Temple of Ramesses",         "1265 BC",
            "The great rock-cut temples of Abu Simbel must be completed for the Pharaoh."),
        new(44, "Ramses in the Valley",     "Eternal Glory",              "1255 BC",
            "The final chapter of Ramesses II's story is written in stone and gold."),
        // Cleopatra — Ramses II
        new(45, "Pi-Yer",                   "City of Ramesses",           "1250 BC",
            "The great capital of Ramesses II must be built to reflect his eternal glory."),
        new(46, "Migdol",                   "Eastern Fortress",           "1230 BC",
            "A great fortress guards Egypt's eastern border against all invaders."),
        new(47, "Tanis",                    "Delta Capital",              "1210 BC",
            "The new delta capital must replace Memphis as Egypt's political heart."),
        // Cleopatra — Cleopatra's Capital
        new(48, "Alexandria",               "City of the Ptolemies",      "280 BC",
            "Alexandria must grow into the greatest city of the ancient world."),
        new(49, "Alexandria (Siege)",       "City Under Threat",          "48 BC",
            "Alexandria faces its greatest crisis as Roman power grows."),
        new(50, "Maritis",                  "Battle of Maritis",          "47 BC",
            "The decisive battle for Egypt's future is fought near this city."),
        new(51, "Alexandria (Final)",       "Cleopatra's Last Stand",     "32 BC",
            "The final defense of Egypt's independence rests on Alexandria's strength."),
        new(52, "Actium",                   "End of an Era",              "31 BC",
            "The last battle of independent Egypt is fought at Actium. A dynasty ends."),
    ];

    public static readonly CampaignDef[] Pharaoh =
    [
        new(0, "Predynastic Period",
            "",
            [0, 1, 2]),
        new(1, "Archaic Period",
            "The Two Lands are unified under a single Pharaoh and Egypt enters its first great age. Your family must prove itself worthy to lead one of history's earliest civilizations.",
            [3, 4, 5, 6, 7]),
        new(2, "Old Kingdom",
            "The age of pyramid-building reaches its zenith. Your family oversees the construction of monuments that will endure for eternity, managing complex logistics and vast workforces.",
            [8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22]),
        new(3, "Middle Kingdom",
            "After a period of division, Egypt reunifies and embarks on a new golden age. Your family rises again to leadership, building great cities and securing Egypt's borders.",
            [23, 24, 25, 26, 27, 28, 29, 30, 31]),
        new(4, "New Kingdom",
            "Egypt reaches the height of its imperial power. Your family leads a nation of conquerors and builders, extending Egypt's dominion from Nubia to the Levant.",
            [32, 33, 34, 35, 36, 37]),
    ];

    public static readonly CampaignDef[] Cleopatra =
    [
        new(5, "Valley of the Kings",
            "In the hidden valley west of Thebes, Egypt's greatest rulers are laid to rest. Your family oversees the construction of tombs that must remain secret yet magnificent.",
            [38, 39, 40]),
        new(6, "Ancient Conquerors",
            "The warrior Pharaohs of the Ramesside dynasty forge an empire across the ancient world. Your family follows the armies and builds cities in distant conquered lands.",
            [41, 42, 43, 44]),
        new(7, "Ramses II",
            "The greatest of all Pharaohs, Ramesses the Great, reshapes Egypt in his own image. Your family serves his grand vision of eternal monuments and mighty cities.",
            [45, 46, 47]),
        new(8, "Cleopatra's Capital",
            "The last dynasty of Pharaohs rules from the magnificent city of Alexandria. Your family serves the legendary Cleopatra as Rome's power grows and Egypt faces its final test.",
            [48, 49, 50, 51, 52]),
    ];
}
