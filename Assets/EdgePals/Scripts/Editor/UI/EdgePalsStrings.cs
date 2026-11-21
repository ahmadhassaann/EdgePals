using System.Collections.Generic;
using EdgePals.Data;
using EdgePals.Session;
using EdgePals.UI;
using UnityEditor;
using UnityEngine;

namespace EdgePals.EditorTools.UI
{
    /// <summary>
    /// Every player-facing string (P09 HUD, P10 menus), English first, plus the Urdu table:
    /// same keys, placeholder text marked "TODO(ur)" until a translator fills it in. Urdu is
    /// right-to-left; real translations are laid out right to left, placeholders are not.
    /// Track, cup, pet and wardrobe names are generated from their assets so nothing is missed.
    /// </summary>
    public static class EdgePalsStrings
    {
        private const string Folder = "Assets/EdgePals/UI/Localization";
        public const string EnglishPath = Folder + "/Strings_en.asset";
        public const string UrduPath = Folder + "/Strings_ur.asset";
        public const string SetPath = Folder + "/Localization.asset";

        public static LocalizationSet BuildAll()
        {
            EdgePals.EditorTools.Visuals.EdgePalsVisualsContent.EnsureFolder(Folder);
            List<LocalizedEntry> english = English();

            LocalizationTable en = GetOrCreate(EnglishPath);
            en.EditorSet("en", "English", false, english);
            EditorUtility.SetDirty(en);

            var urdu = new List<LocalizedEntry>(english.Count);
            foreach (LocalizedEntry entry in english)
            {
                urdu.Add(new LocalizedEntry { key = entry.key, text = LocalizationService.TodoPrefix + "(ur): " + entry.text });
            }

            LocalizationTable ur = GetOrCreate(UrduPath);
            ur.EditorSet("ur", "Urdu", true, urdu);
            EditorUtility.SetDirty(ur);

            var set = AssetDatabase.LoadAssetAtPath<LocalizationSet>(SetPath);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<LocalizationSet>();
                AssetDatabase.CreateAsset(set, SetPath);
            }

            set.EditorSet(new List<LocalizationTable> { en, ur });
            EditorUtility.SetDirty(set);
            return set;
        }

        private static LocalizationTable GetOrCreate(string path)
        {
            var table = AssetDatabase.LoadAssetAtPath<LocalizationTable>(path);
            if (table == null)
            {
                table = ScriptableObject.CreateInstance<LocalizationTable>();
                AssetDatabase.CreateAsset(table, path);
            }

            return table;
        }

        private static List<LocalizedEntry> English()
        {
            var e = new List<LocalizedEntry>(256);
            void Add(string key, string text) => e.Add(new LocalizedEntry { key = key, text = text });

            // ----- Race HUD (P09) -----
            Add("hud.go", "GO!");
            Add("hud.place.st", "st");
            Add("hud.place.nd", "nd");
            Add("hud.place.rd", "rd");
            Add("hud.place.th", "th");
            Add("hud.score", "Score");
            Add("hud.coins", "Coins");
            Add("hud.stars", "Stars");
            Add("hud.combo", "x{0}");
            Add("hud.kmh", "km/h");
            Add("hud.zoomies", "Zoomies!");
            Add("hud.ready", "Ready!");
            Add("hud.round", "Round {0}/{1}");
            Add("hud.metres", "{0} m");
            Add("hud.popup.perfect", "+{0} Perfect!");
            Add("hud.popup.nearmiss", "+{0} Close one!");
            Add("hud.popup.star", "+{0} Star!");
            Add("hud.popup.powerup", "+{0} Power-up!");
            Add("hud.callout.passedyou", "{name} passed you!");
            Add("hud.callout.youpassed", "You passed {name}!");
            Add("hud.finish", "FINISH!");
            Add("hud.finish.1", "1st place!");
            Add("hud.finish.2", "2nd place!");
            Add("hud.finish.3", "3rd place!");
            Add("hud.finish.4", "4th place!");
            Add("hud.greatrun", "Great run!");
            Add("hud.paused", "Paused");
            Add("hud.resume", "Play");
            Add("hud.restart", "Restart");
            Add("hud.settings", "Settings");
            Add("hud.quit", "Home");
            Add("hud.quit.ask", "Leave the race?");
            Add("hud.back", "Back");
            Add("hud.music.on", "Music: On");
            Add("hud.music.off", "Music: Off");
            Add("hud.sound.on", "Sounds: On");
            Add("hud.sound.off", "Sounds: Off");
            Add("menu.music.loud", "Music: Loud");
            Add("menu.music.medium", "Music: Medium");
            Add("menu.music.quiet", "Music: Quiet");
            Add("menu.music.off", "Music: Off");
            Add("menu.sound.loud", "Sounds: Loud");
            Add("menu.sound.medium", "Sounds: Medium");
            Add("menu.sound.quiet", "Sounds: Quiet");
            Add("menu.sound.off", "Sounds: Off");
            Add("hud.graphics.auto", "Graphics: Auto");
            Add("hud.graphics.low", "Graphics: Low");
            Add("hud.graphics.medium", "Graphics: Medium");
            Add("hud.graphics.high", "Graphics: High");

            // ----- Menus (P10) -----
            Add("menu.title", "EdgePals");
            Add("menu.loading", "Loading...");
            Add("menu.play", "Grand Prix");
            Add("menu.quickrace", "Quick Race");
            Add("menu.endless", "Endless");
            Add("menu.friends", "Friends");
            Add("menu.wardrobe", "Wardrobe");
            Add("menu.stickers", "Stickers");
            Add("menu.trophies", "Trophies");
            Add("menu.settings", "Settings");
            Add("menu.back", "Back");
            Add("menu.next", "Next");
            Add("menu.go", "Go!");
            Add("menu.ok", "OK");
            Add("menu.yes", "Yes");
            Add("menu.no", "No");
            Add("menu.quit.ask", "Leave the game?");
            Add("menu.choose.pet", "Choose your pet");
            Add("menu.choose.cup", "Choose a cup");
            Add("menu.choose.track", "Choose a track");
            Add("menu.bots", "Bots");
            Add("menu.easy", "Easy");
            Add("menu.normal", "Normal");
            Add("menu.hard", "Hard");
            Add("menu.notyet", "Not yet");
            Add("menu.cup.locked", "Finish {name} first");
            Add("menu.stat.speed", "Speed");
            Add("menu.stat.agility", "Agility");
            Add("menu.stat.jump", "Jump");
            Add("menu.locked", "Locked");
            Add("menu.unlock.races", "Finish races: {0}/{1}");
            Add("menu.unlock.stars", "Collect stars: {0}/{1}");
            Add("menu.unlock.trophies", "Win a cup trophy: {0}/{1}");
            Add("menu.unlocked", "New friend: {name}!");
            Add("menu.soon.friends", "Racing with friends is coming soon!");
            Add("menu.soon.stickers", "Stickers are coming soon!");
            Add("menu.soon.trophies", "The trophy room is coming soon!");
            Add("menu.wear", "Wear");
            Add("menu.takeoff", "Take off");
            Add("menu.buy", "{0}");
            Add("menu.needstars", "Needs {0} stars");
            Add("menu.needcoins", "{0} more coins");
            Add("menu.tab.0", "Hats");
            Add("menu.tab.1", "Glasses");
            Add("menu.tab.2", "Scarves");
            Add("menu.tab.3", "Fur");
            Add("menu.tab.4", "Trails");
            Add("menu.tab.5", "Dances");
            Add("menu.new", "NEW");
            Add("menu.vibration.on", "Buzz: On");
            Add("menu.vibration.off", "Buzz: Off");
            Add("menu.lefthanded.on", "Left hand: On");
            Add("menu.lefthanded.off", "Left hand: Off");

            // P15: accessibility settings and Puppy School.
            Add("menu.reducemotion.on", "Calm: On");
            Add("menu.reducemotion.off", "Calm: Off");
            Add("menu.largehud.on", "Big HUD: On");
            Add("menu.largehud.off", "Big HUD: Off");
            Add("menu.tapcontrols.on", "Tap buttons: On");
            Add("menu.tapcontrols.off", "Tap buttons: Off");
            Add("menu.tutorial", "Puppy School");
            Add("tutorial.lane", "Swipe left or right!");
            Add("tutorial.dodge", "Swipe to move away!");
            Add("tutorial.thisway", "Swipe this way!");
            Add("tutorial.jump", "Swipe up to jump!");
            Add("tutorial.slide", "Swipe down to slide!");
            Add("tutorial.coins", "Grab the Paw Coins!");
            Add("tutorial.zoomies", "Zoomies! Super speed!");
            Add("tutorial.signature", "Tap your star move!");
            Add("tutorial.finish", "Run to the finish!");
            Add("tutorial.great", "Great!");
            Add("tutorial.done", "You did it! Well done!");
            Add("tutorial.skip", "Skip");
            Add("hint.powerup.zoomies", "Zoomies: super speed!");
            Add("hint.powerup.bubble_shield", "Bubble: one bump is free!");
            Add("hint.powerup.paw_magnet", "Magnet: coins fly to you!");
            Add("hint.powerup.spring_paws", "Spring Paws: big jumps!");
            Add("hint.powerup.double_coins", "Double coins!");
            Add("menu.howto", "How to play");
            Add("menu.howto.0", "Swipe left or right to change lanes");
            Add("menu.howto.1", "Swipe up to jump");
            Add("menu.howto.2", "Swipe down to slide");
            Add("menu.howto.3", "Tap twice for your pet's special move");
            Add("menu.credits", "Credits");
            Add("menu.credits.thanks", "EdgePals is made with free art. Thank you to:");
            Add("menu.parents", "Parents");
            Add("menu.parent.title", "For grown-ups");
            Add("menu.parent.hold", "Grown-ups: press and hold");
            Add("menu.parent.question", "Type the answer");
            Add("menu.parent.online.on", "Online play: On");
            Add("menu.parent.online.off", "Online play: Off");
            Add("menu.parent.privacy",
                "EdgePals has no ads, no purchases, no chat and no online play. It does not collect any personal data: " +
                "progress is saved only on this device, and nothing is sent anywhere. Reset progress here deletes it.");
            Add("menu.parent.privacy.online",
                "EdgePals has no ads, no purchases and no chat. Progress is saved only on this device. " +
                "Online play stays off until you switch it on here. When on, it uses a random player id, made-up " +
                "nicknames and preset emotes only, and connects through Unity's servers, which see the device's " +
                "internet address.");
            Add("menu.parent.reset", "Reset progress");
            Add("menu.parent.reset.ask", "Delete all coins, pets and items?");
            Add("menu.results", "Results");
            Add("menu.cupresults", "Cup results");
            Add("menu.you", "You");
            Add("menu.nextround", "Next round");
            Add("menu.again", "Race again");
            Add("menu.menu", "Menu");
            Add("menu.distance", "Distance");
            Add("menu.coins", "Coins");
            Add("menu.stars", "Stars");
            Add("menu.style", "Style");
            Add("menu.combo", "Best combo");
            Add("menu.score", "Score");
            Add("trophy.Ribbon", "Ribbon");
            Add("trophy.Bronze", "Bronze");
            Add("trophy.Silver", "Silver");
            Add("trophy.Gold", "Gold");

            // ----- Multiplayer (P11). No free text anywhere: codes and nicknames come from word lists. -----
            Add("net.title", "Play with friends");
            Add("net.host", "Make a room");
            Add("net.join", "Join a room");
            Add("net.quick", "Quick Race");
            Add("net.join.go", "Join");
            Add("net.join.step0", "Pick the first word");
            Add("net.join.step1", "Pick the animal");
            Add("net.join.step2", "Pick the first number");
            Add("net.join.step3", "Pick the second number");
            Add("net.join.step4", "Tap Join!");
            Add("net.connecting", "Connecting...");
            Add("net.mode.online", "Race with friends anywhere");
            Add("net.mode.local", "Test mode: this computer or the same Wi-Fi");
            // P17: Families policy asks for an online-safety reminder before children play together.
            Add("net.safety", "Play safe online: never tell anyone your name, school or where you live. Just pets, waves and hearts!");
            Add("net.parent.needed", "Ask a grown-up to switch on online play in the parent area");
            Add("net.error.host", "Could not make a room. Try again soon!");
            Add("net.error.join", "Could not find that room. Check the code!");
            Add("net.error.quick", "Could not find a race. Try again soon!");
            Add("net.code", "Room code");
            Add("net.bot", "Computer pet");
            Add("net.empty", "Waiting...");
            Add("net.ready.on", "Ready!");
            Add("net.ready.off", "Ready?");
            Add("net.mode.cup", "Cup");
            Add("net.mode.single", "One race");
            Add("net.wait.ready", "Waiting for everyone to be ready");
            Add("net.wait.host", "Waiting for the host to start");
            Add("net.quick.wait", "Starting soon - computer pets fill empty places");
            Add("net.leave.ask", "Leave the room?");
            Add("net.roomclosed", "The room has closed. Well played!");
            Add("net.waiting", "Waiting for the host");
            Add("net.hostleft", "Race ended - well done!");
            Add("net.backtoroom", "Back to room");

            // ----- Progression (P12): rewards, missions, album, trophies, gifts, letters -----
            Add("prog.today", "Today");
            Add("prog.gift", "Gift");
            Add("prog.gift.coins", "Daily gift: {coins} coins!");
            Add("prog.gift.sticker", "Daily gift: a new sticker and {coins} coins!");
            Add("prog.gift.tomorrow", "You opened today's gift. Another one tomorrow!");
            Add("prog.pawlevel", "Paw Level {level}  (score x{x})");
            Add("prog.missions.all", "All 3 missions done! Paw Level {level}: score x{x}");
            Add("prog.letters.done", "You found P-A-W-S! +{coins} coins");
            Add("prog.cup.unlocked", "New cup open: {name}!");
            Add("prog.page.complete", "Album page complete: {name}!");
            Add("prog.page.done", "Page complete!");
            Add("prog.page.reward", "Fill the page to win this!");
            Add("prog.reward.item", "You got: {name}");
            Add("prog.reward.detail", "+{place} place\n+{score} score");
            Add("prog.levelup", "{name} reached level {level}!");
            Add("prog.levelup.short", "Level up!");
            Add("prog.level", "Level {level}  +{xp} XP");
            Add("prog.newbest", "New best!");
            Add("prog.trophies", "Trophies");
            Add("prog.trophy.none", "Not won yet");
            Add("prog.trophy.locked", "Locked");
            Add("prog.unlock.level", "Pet level: {0}/{1}");
            Add("prog.unlock.page", "Album page: {0}/{1}");
            Add("album.title", "Sticker album");
            Add("album.page.meadow", "Sunny Meadow");
            Add("album.page.river", "Splashy River");
            Add("album.page.snow", "Frosty Peaks");
            Add("album.page.desert", "Golden Desert");
            Add("album.page.volcano", "Glow Volcano");
            Add("album.page.trophies", "Trophies");
            Add("album.page.treasures", "Treasures");
            Add("mission.jumps", "Jump {0} times");
            Add("mission.slides", "Slide {0} times");
            Add("mission.coins", "Collect {0} coins");
            Add("mission.powerups", "Use {0} power-ups");
            Add("mission.top2.once", "Finish 2nd or better");
            Add("mission.top2", "Finish 2nd or better {0} times");
            Add("mission.perfect", "{0} perfect jumps or slides");
            Add("mission.stars", "Collect {0} stars");
            Add("mission.nearmiss", "{0} close dodges");
            Add("mission.races", "Finish {0} races");
            Add("mission.cup.meadow", "Race a cup round in Sunny Meadow");
            Add("mission.cup.river", "Race a cup round by Splashy River");
            Add("mission.cup.snow", "Race a cup round on Frosty Peaks");
            Add("mission.cup.desert", "Race a cup round in Golden Desert");
            Add("mission.cup.volcano", "Race a cup round at Glow Volcano");

            // ----- Signature moves -----
            Add("sig.happy_bark.desc", "Happy Bark: a bubble shield and bonus coins");
            Add("sig.cat_dash.desc", "Cat Dash: a super-quick lane hop");
            Add("sig.super_hop.desc", "Super Hop: a giant jump over crates");
            Add("sig.mini_zoomies.desc", "Mini Zoomies: a short burst of speed");

            // ----- Names from the assets -----
            PetCatalog pets = EdgePals.EditorTools.Pets.EdgePalsPetBuilder.LoadCatalog();
            if (pets != null)
            {
                foreach (PetDefinition pet in pets.Pets)
                {
                    if (pet != null)
                    {
                        Add(pet.NameKey, pet.DisplayName);
                    }
                }
            }

            foreach (CosmeticSpec item in CosmeticSpecs.All)
            {
                Add("cosmetic." + item.Id, item.Name);
            }

            var sessions = AssetDatabase.LoadAssetAtPath<SessionCatalog>(EdgePalsSessionContent.CatalogPath);
            if (sessions != null)
            {
                foreach (CupDefinition cup in sessions.Cups)
                {
                    if (cup != null && !string.IsNullOrEmpty(cup.NameKey))
                    {
                        Add(cup.NameKey, cup.DisplayName);
                    }
                }

                if (sessions.Tracks != null)
                {
                    foreach (TrackDefinition track in sessions.Tracks.Tracks)
                    {
                        if (track != null)
                        {
                            Add("track." + track.TrackId, track.DisplayName);
                        }
                    }
                }
            }

            return e;
        }
    }
}
