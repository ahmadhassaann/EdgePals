using System;
using System.Collections.Generic;
using EdgePals.Data;
using EdgePals.Race;
using EdgePals.Session;
using EdgePals.Utilities;

namespace EdgePals.Progression
{
    /// <summary>
    /// P12: daily missions, the daily gift and the weekly P-A-W-S letter hunt. Everything is
    /// keyed by the date (<see cref="ProgressClock"/>); nothing is ever taken away for missing
    /// a day - there are no streaks.
    /// </summary>
    public sealed partial class ProfileService
    {
        public const int LetterCount = 4;
        private const int AllLetters = (1 << LetterCount) - 1;

        private readonly List<MissionDefinition> _pickBuffer = new List<MissionDefinition>(MissionPool.PerDay);

        // -----------------------------------------------------------------
        // Daily missions
        // -----------------------------------------------------------------

        /// <summary>Makes sure today's missions are the ones in the save (a new date picks new ones).</summary>
        public MissionDay EnsureTodaysMissions()
        {
            MissionDay day = Data.missionDay;
            MissionPool pool = Progression != null ? Progression.Missions : null;
            int today = ProgressClock.DayKey;
            if (day.dayKey == today && day.missionIds.Count == MissionPool.PerDay || pool == null)
            {
                return day;
            }

            pool.PickForDay(today, _pickBuffer);
            day.dayKey = today;
            day.missionIds.Clear();
            day.progress.Clear();
            day.done.Clear();
            day.allDoneRewarded = false;
            for (int i = 0; i < _pickBuffer.Count; i++)
            {
                day.missionIds.Add(_pickBuffer[i].MissionId);
                day.progress.Add(0);
                day.done.Add(false);
            }

            return day;
        }

        public int MissionCount => EnsureTodaysMissions().missionIds.Count;

        /// <summary>Today's mission <paramref name="index"/>: what it is, how far it has got, whether it is done.</summary>
        public MissionDefinition Mission(int index, out int progress, out bool done)
        {
            MissionDay day = EnsureTodaysMissions();
            progress = 0;
            done = false;
            if (index < 0 || index >= day.missionIds.Count || Progression == null || Progression.Missions == null)
            {
                return null;
            }

            progress = day.progress[index];
            done = day.done[index];
            return Progression.Missions.Find(day.missionIds[index]);
        }

        private void AddMissionProgress(RaceResults results, RaceTally tally, RaceSession session)
        {
            MissionPool pool = Progression != null ? Progression.Missions : null;
            if (pool == null)
            {
                return;
            }

            MissionDay day = EnsureTodaysMissions();
            RacerResult player = results.PlayerResult;
            for (int i = 0; i < day.missionIds.Count; i++)
            {
                MissionDefinition mission = pool.Find(day.missionIds[i]);
                if (mission == null || day.done[i])
                {
                    continue;
                }

                int amount = Amount(mission, results, player, tally, session);
                if (amount <= 0)
                {
                    continue;
                }

                day.progress[i] = Math.Min(mission.Target, day.progress[i] + amount);
                if (day.progress[i] < mission.Target)
                {
                    continue;
                }

                day.done[i] = true;
                Data.pawCoins += mission.RewardCoins;
                AddStickerInternal(mission.RewardStickerId);
                Celebrate(CelebrationKind.MissionDone, mission.MissionId, mission.RewardCoins);
                GameLog.Info("Daily mission done: " + mission.MissionId + " (+" + mission.RewardCoins + " coins).");
            }

            bool all = day.missionIds.Count > 0;
            for (int i = 0; i < day.done.Count; i++)
            {
                all &= day.done[i];
            }

            if (all && !day.allDoneRewarded)
            {
                day.allDoneRewarded = true;
                int max = Progression.MaxPawLevel;
                Data.pawLevel = Math.Min(max, Data.pawLevel + 1);
                Celebrate(CelebrationKind.AllMissionsDone, string.Empty, Data.pawLevel);
                GameLog.Info("All daily missions done: Paw Level " + Data.pawLevel + ".");
            }
        }

        private static int Amount(MissionDefinition mission, RaceResults results, RacerResult player, RaceTally tally, RaceSession session)
        {
            switch (mission.Kind)
            {
                case MissionKind.Jumps:
                    return tally.Jumps;
                case MissionKind.Slides:
                    return tally.Slides;
                case MissionKind.CollectCoins:
                    return results.PawCoins;
                case MissionKind.UsePowerUps:
                    return player.Stats.PowerUpsUsed;
                case MissionKind.FinishTopTwo:
                    return !results.IsEndless && player.Finished && player.Position <= 2 ? 1 : 0;
                case MissionKind.PerfectActions:
                    return player.Stats.PerfectActions;
                case MissionKind.CollectStars:
                    return results.Stars;
                case MissionKind.NearMisses:
                    return player.Stats.NearMisses;
                case MissionKind.FinishRaces:
                    return player.Finished || results.IsEndless ? 1 : 0;
                case MissionKind.CupRoundInWorld:
                    if (session == null || session.Mode != GameModeType.Cup)
                    {
                        return 0;
                    }

                    TrackDefinition track = session.CurrentTrack;
                    if (string.IsNullOrEmpty(mission.WorldId))
                    {
                        return 1;
                    }

                    if (track == null || !track.HasLegs)
                    {
                        return 0;
                    }

                    for (int l = 0; l < track.Legs.Count; l++)
                    {
                        if (track.Legs[l].world != null && track.Legs[l].world.WorldId == mission.WorldId)
                        {
                            return 1;
                        }
                    }

                    return 0;
                default:
                    return 0;
            }
        }

        // -----------------------------------------------------------------
        // Daily gift
        // -----------------------------------------------------------------

        /// <summary>Today's gift (fixed by date, shown before opening), or null.</summary>
        public DailyGift TodaysGift => Progression != null && Progression.Gifts != null ? Progression.Gifts.For(ProgressClock.DayNumber) : null;

        public bool GiftAvailable => TodaysGift != null && Data.lastGiftDayKey != ProgressClock.DayKey;

        /// <summary>Opens today's gift. False if it was already opened today.</summary>
        public bool OpenGift()
        {
            DailyGift gift = TodaysGift;
            if (gift == null || !GiftAvailable)
            {
                return false;
            }

            Data.lastGiftDayKey = ProgressClock.DayKey;
            bool sticker = AddStickerInternal(gift.stickerId);
            int coins = gift.coins;
            if (!sticker && coins <= 0)
            {
                coins = 20;
            }

            Data.pawCoins += coins;
            GameLog.Info("Daily gift opened: " + coins + " coins" + (sticker ? " and sticker " + gift.stickerId : string.Empty) + ".");
            Commit();
            return true;
        }

        // -----------------------------------------------------------------
        // Letter hunt (P-A-W-S)
        // -----------------------------------------------------------------

        /// <summary>Letters found so far (bit per letter). They stay found until the set is complete.</summary>
        public int LettersFound => Data.letterHunt.foundMask & AllLetters;

        /// <summary>This week's set is already complete (the hunt rests until next week).</summary>
        public bool LetterSetDoneThisWeek => Data.letterHunt.completedWeek == ProgressClock.WeekKey;

        /// <summary>The letter to hide in the next race (one per race at most), or -1.</summary>
        public int NextLetterForRace()
        {
            if (Progression == null || LetterSetDoneThisWeek)
            {
                return -1;
            }

            for (int i = 0; i < LetterCount; i++)
            {
                if ((Data.letterHunt.foundMask & (1 << i)) == 0)
                {
                    return i;
                }
            }

            return -1;
        }

        private void FindLetter(int letter)
        {
            if (letter < 0 || letter >= LetterCount || LetterSetDoneThisWeek)
            {
                return;
            }

            LetterHunt hunt = Data.letterHunt;
            hunt.foundMask |= 1 << letter;
            if ((hunt.foundMask & AllLetters) != AllLetters)
            {
                return;
            }

            int coins = Progression != null ? Progression.LetterHuntCoins : 0;
            Data.pawCoins += coins;
            AddStickerInternal(Progression != null ? Progression.LetterHuntStickerId : null);
            hunt.foundMask = 0;
            hunt.completedWeek = ProgressClock.WeekKey;
            hunt.setsCompleted++;
            Celebrate(CelebrationKind.LetterSetComplete, string.Empty, coins);
            GameLog.Info("Letter hunt complete: +" + coins + " coins.");
        }
    }
}
