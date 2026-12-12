using Gms.Models.Dto;

namespace Gms.Services;

// Rule based: goal, level and days per week choose a split; each slot of a day takes one exercise the gym can offer.
public static class WorkoutPlanGenerator
{
    private enum DayKind { FullBody, Upper, Lower, Push, Pull, Legs }

    private static readonly Dictionary<DayKind, string[]> Slots = new()
    {
        [DayKind.FullBody] = ["SQUAT", "PUSH_H", "PULL_H", "HINGE", "PUSH_V", "PULL_V", "CORE"],
        [DayKind.Upper] = ["PUSH_H", "PULL_H", "PUSH_V", "PULL_V", "SHOULDER_ISO", "BICEPS", "TRICEPS"],
        [DayKind.Lower] = ["SQUAT", "HINGE", "LUNGE", "LEG_ISO", "GLUTE", "CALF", "CORE"],
        [DayKind.Push] = ["PUSH_H", "PUSH_V", "PUSH_H", "CHEST_ISO", "SHOULDER_ISO", "TRICEPS"],
        [DayKind.Pull] = ["PULL_V", "PULL_H", "PULL_H", "SHOULDER_ISO", "BICEPS", "CORE"],
        [DayKind.Legs] = ["SQUAT", "HINGE", "LUNGE", "LEG_ISO", "LEG_ISO", "CALF"]
    };

    private static readonly HashSet<string> SteadyCardio =
    [
        "TREADMILL_WALK_OR_RUN", "INCLINE_TREADMILL_WALK", "ELLIPTICAL", "STATIONARY_BIKE", "SPIN_BIKE_INTERVALS",
        "ROWING_MACHINE", "STAIR_CLIMBER", "BRISK_WALK"
    ];

    private static readonly Dictionary<string, int> LevelRank = new() { ["BEGINNER"] = 0, ["INTERMEDIATE"] = 1, ["ADVANCED"] = 2 };

    public static string GoalLabel(string goal) => goal switch
    {
        "FAT_LOSS" => "Fat loss",
        "MUSCLE_GAIN" => "Muscle gain",
        "STRENGTH" => "Strength",
        _ => "General fitness"
    };

    private static List<(DayKind Kind, string Name)> Split(string level, int days) => Math.Clamp(days, 1, 6) switch
    {
        1 => [(DayKind.FullBody, "Full body")],
        2 => [(DayKind.FullBody, "Full body A"), (DayKind.FullBody, "Full body B")],
        3 when level == "BEGINNER" => [(DayKind.FullBody, "Full body A"), (DayKind.FullBody, "Full body B"), (DayKind.FullBody, "Full body C")],
        3 => [(DayKind.Push, "Push"), (DayKind.Pull, "Pull"), (DayKind.Legs, "Legs")],
        4 => [(DayKind.Upper, "Upper A"), (DayKind.Lower, "Lower A"), (DayKind.Upper, "Upper B"), (DayKind.Lower, "Lower B")],
        5 => [(DayKind.Push, "Push"), (DayKind.Pull, "Pull"), (DayKind.Legs, "Legs"), (DayKind.Upper, "Upper"), (DayKind.Lower, "Lower")],
        _ => [(DayKind.Push, "Push A"), (DayKind.Pull, "Pull A"), (DayKind.Legs, "Legs A"), (DayKind.Push, "Push B"), (DayKind.Pull, "Pull B"), (DayKind.Legs, "Legs B")]
    };

    public static List<PlanDaySave> Generate(string goal, string level, int daysPerWeek, IEnumerable<ExerciseRow> exercises)
    {
        var userRank = LevelRank[level];
        var usable = exercises.Where(e => e.Available).ToList();
        var used = new HashSet<long>();
        var variant = new Dictionary<DayKind, int>();
        var cardio = usable.Where(e => SteadyCardio.Contains(e.Code) && LevelRank[e.Level] <= userRank).OrderBy(e => e.Name).ToList();
        var days = new List<PlanDaySave>();
        var cardioNext = 0;

        foreach (var (kind, name) in Split(level, daysPerWeek))
        {
            var v = variant.GetValueOrDefault(kind);
            variant[kind] = v + 1;
            var day = new PlanDaySave { Name = name };
            var seenSlots = new Dictionary<string, int>();

            foreach (var slot in Slots[kind])
            {
                var occurrence = seenSlots[slot] = seenSlots.GetValueOrDefault(slot) + 1;
                var pick = Pick(usable, slot, userRank, used, occurrence - 1 + v);
                if (pick == null)
                    continue;
                used.Add(pick.Id);
                day.Exercises.Add(Prescribe(pick, goal, level));
            }

            var wantsCardio = goal == "FAT_LOSS" || (goal == "GENERAL_FITNESS" && days.Count % 2 == 0);
            if (wantsCardio && cardio.Count > 0)
            {
                var finisher = cardio[cardioNext++ % cardio.Count];
                day.Exercises.Add(Prescribe(finisher, goal, level));
            }

            if (day.Exercises.Count > 0)
                days.Add(day);
        }
        return days;
    }

    // Easiest first for a beginner, most demanding first for the others; the same exercise is not repeated while others remain.
    private static ExerciseRow? Pick(List<ExerciseRow> usable, string slot, int userRank, HashSet<long> used, int index)
    {
        var all = usable.Where(e => e.Slot == slot && LevelRank[e.Level] <= userRank)
            .OrderByDescending(e => e.IsCompound)
            .ThenBy(e => userRank == 0 ? LevelRank[e.Level] : -LevelRank[e.Level])
            .ThenBy(e => e.Equipment == "No equipment")
            .ThenBy(e => e.Name)
            .ToList();
        if (all.Count == 0)
            return null;
        var fresh = all.Where(e => !used.Contains(e.Id)).ToList();
        var pool = fresh.Count > 0 ? fresh : all;
        return pool[index % pool.Count];
    }

    private static PlanExerciseSave Prescribe(ExerciseRow e, string goal, string level)
    {
        var beginner = level == "BEGINNER";
        if (e.Slot == "CARDIO")
            return new PlanExerciseSave { ExerciseId = e.Id, Sets = 1, DurationSec = goal == "FAT_LOSS" ? 1200 : 600, RestSec = 0 };
        if (e.IsTimed)
            return new PlanExerciseSave { ExerciseId = e.Id, Sets = 3, DurationSec = beginner ? 30 : 45, RestSec = 45 };
        if (e.Slot == "CORE")
            return new PlanExerciseSave { ExerciseId = e.Id, Sets = 3, RepMin = 12, RepMax = 20, RestSec = 45 };

        var compound = e.IsCompound;
        var (sets, min, max, rest) = (goal, compound) switch
        {
            ("FAT_LOSS", true) => (3, 10, 12, 60),
            ("FAT_LOSS", false) => (3, 12, 15, 45),
            ("MUSCLE_GAIN", true) => (4, 8, 12, 90),
            ("MUSCLE_GAIN", false) => (3, 10, 15, 60),
            ("STRENGTH", true) => beginner ? (3, 6, 10, 120) : level == "INTERMEDIATE" ? (4, 4, 6, 150) : (5, 3, 5, 180),
            ("STRENGTH", false) => (3, 8, 12, 60),
            (_, true) => (3, 8, 12, 75),
            _ => (3, 12, 15, 60)
        };

        if (beginner)
            sets = Math.Min(sets, compound ? 3 : 2);
        return new PlanExerciseSave { ExerciseId = e.Id, Sets = sets, RepMin = min, RepMax = max, RestSec = rest };
    }
}
