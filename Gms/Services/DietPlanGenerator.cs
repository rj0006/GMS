using Gms.Models.Dto;

namespace Gms.Services;

// Rule based: five meals from common foods the person can eat, portions adjusted to the calorie and protein targets.
public static class DietPlanGenerator
{
    private enum Role { Carb, Protein, Fixed }

    private record Slot(Role Role, string[] Foods, double Base = 1);

    private record MealDef(string Name, double Share, Slot[] Slots);

    private class Item(FoodRow food, double servings, Role role)
    {
        public FoodRow Food { get; } = food;
        public double Servings { get; set; } = servings;
        public Role Role { get; } = role;
        public double Kcal => Servings * (double)Food.Kcal;
        public double Protein => Servings * (double)Food.ProteinG;
        public double Step => Steps.GetValueOrDefault(Food.Code, 0.5);
        public double Max => MaxServings.GetValueOrDefault(Food.Code, Role == Role.Protein ? 3 : 4);
        public bool CanGrow => Servings + Step <= Max;
        public bool CanShrink => Servings - Step >= Step;
    }

    private class Meal(MealDef def, List<Item> items)
    {
        public MealDef Def { get; } = def;
        public List<Item> Items { get; } = items;
    }

    private static readonly Dictionary<string, double> Steps = new() { ["ROTI_CHAPATI"] = 1, ["BOILED_EGG"] = 1, ["EGG_WHITE"] = 1, ["BROWN_BREAD"] = 1 };
    private static readonly Dictionary<string, double> MaxServings = new()
    {
        ["ROTI_CHAPATI"] = 6, ["PANEER"] = 1.5, ["PANEER_BHURJI"] = 2, ["ALMONDS"] = 2, ["BOILED_EGG"] = 4, ["EGG_WHITE"] = 10,
        ["WHEY_PROTEIN"] = 2, ["SOYA_CHUNKS_DRY_WEIGHT"] = 2.5, ["BESAN_CHILLA"] = 3, ["ROASTED_CHANA"] = 3, ["SPROUTED_MOONG"] = 3
    };

    private static readonly string[] NonVegMain = ["CHICKEN_BREAST_COOKED", "GRILLED_FISH", "TANDOORI_CHICKEN", "CHICKEN_CURRY", "PRAWNS_COOKED", "FISH_CURRY"];
    private static readonly string[] VegMain = ["SOYA_CHUNKS_DRY_WEIGHT", "TOFU", "PANEER", "PANEER_BHURJI", "SPROUTED_MOONG"];

    public static IReadOnlyList<PlanMealSave> Generate(DietTargets targets, string foodType, string goal, string? dislikes, IEnumerable<FoodRow> foods)
    {
        var banned = (dislikes ?? "").ToLowerInvariant().Split([',', ';', '/', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(t => t.Length >= 3).ToList();
        var allowed = foods.Where(f => Suits(f.Diet, foodType) && !banned.Any(b => f.Name.ToLowerInvariant().Contains(b))).ToDictionary(f => f.Code);

        var fatLoss = goal == "FAT_LOSS";
        var gain = goal is "MUSCLE_GAIN" or "STRENGTH";
        string[] eggs = fatLoss ? ["EGG_WHITE", "BOILED_EGG", "OMELETTE_2_EGGS"] : ["BOILED_EGG", "OMELETTE_2_EGGS", "EGG_BHURJI"];
        var protein = foodType == "NONVEG" ? [.. NonVegMain, .. VegMain] : foodType == "EGG" ? [.. eggs, .. VegMain] : VegMain;
        var fruit = gain ? new[] { "BANANA", "MANGO", "APPLE", "ORANGE" } : ["APPLE", "ORANGE", "PAPAYA", "GUAVA", "POMEGRANATE", "BANANA"];

        var defs = new[]
        {
            new MealDef("Breakfast", 0.25,
            [
                new(Role.Carb, ["POHA", "IDLI", "OATS_PORRIDGE_IN_WATER", "UPMA", "PLAIN_DOSA", "DALIA_PORRIDGE", "BROWN_BREAD"]),
                new(Role.Protein, foodType == "VEG" ? ["BESAN_CHILLA", "SPROUTED_MOONG", "PANEER_BHURJI", "GREEK_YOGURT"] : [.. eggs, "BESAN_CHILLA", "SPROUTED_MOONG"]),
                new(Role.Fixed, [fatLoss ? "SKIMMED_MILK" : "TONED_MILK"])
            ]),
            new MealDef("Mid-morning snack", 0.10, [new(Role.Carb, fruit), new(Role.Fixed, ["ALMONDS", "WALNUTS", "ROASTED_CHANA"])]),
            new MealDef("Lunch", 0.30,
            [
                new(Role.Carb, ["ROTI_CHAPATI", "COOKED_BROWN_RICE", "COOKED_WHITE_RICE", "COOKED_QUINOA"], 2),
                new(Role.Fixed, ["DAL_COOKED", "MOONG_DAL_COOKED", "RAJMA_CURRY", "CHOLE_CHICKPEA_CURRY"]),
                new(Role.Fixed, ["MIXED_VEGETABLE_SABZI", "GREEN_LEAFY_VEGETABLE_SABZI"]),
                new(Role.Protein, protein),
                new(Role.Fixed, ["CUCUMBER_TOMATO_SALAD"]),
                new(Role.Fixed, [fatLoss ? "LOW_FAT_CURD" : "CURD_DAHI"])
            ]),
            new MealDef("Evening snack", 0.10,
            [
                new(Role.Fixed, ["BUTTERMILK_CHAAS", "SATTU_DRINK", "COCONUT_WATER"]),
                new(Role.Protein, gain ? ["WHEY_PROTEIN", "ROASTED_CHANA", "SPROUTED_MOONG"] : ["ROASTED_CHANA", "SPROUTED_MOONG", "MAKHANA_ROASTED"]),
                new(Role.Carb, ["MAKHANA_ROASTED", "DATES"], 0.5)
            ]),
            new MealDef("Dinner", 0.25,
            [
                new(Role.Carb, ["ROTI_CHAPATI", "VEGETABLE_KHICHDI", "COOKED_BROWN_RICE"], 2),
                new(Role.Fixed, ["MOONG_DAL_COOKED", "DAL_COOKED"]),
                new(Role.Fixed, ["GREEN_LEAFY_VEGETABLE_SABZI", "MIXED_VEGETABLE_SABZI", "BOILED_VEGETABLES"]),
                new(Role.Protein, protein.Skip(1).Concat(protein.Take(1)).ToArray()),
                new(Role.Fixed, ["CUCUMBER_TOMATO_SALAD"])
            ])
        };

        var meals = new List<Meal>();
        foreach (var def in defs)
        {
            var items = new List<Item>();
            foreach (var slot in def.Slots)
            {
                var food = slot.Foods.Select(c => allowed.GetValueOrDefault(c)).FirstOrDefault(f => f != null && items.All(i => i.Food.Id != f.Id));
                if (food != null)
                    items.Add(new Item(food, slot.Base, slot.Role));
            }
            var meal = new Meal(def, items);
            Balance(meal.Items, targets.Kcal * def.Share, targets.ProteinG * def.Share);
            meals.Add(meal);
        }

        TopUpProtein(meals, allowed, targets);
        FitCalories(meals, targets.Kcal);

        return meals.Where(m => m.Items.Count > 0).Select(m => new PlanMealSave
        {
            Name = m.Def.Name,
            Items = m.Items.Select(i => new PlanMealItemSave { FoodId = i.Food.Id, Servings = (decimal)i.Servings }).ToList()
        }).ToList();
    }

    private static bool Suits(string diet, string foodType) => diet == "VEG" || foodType == "NONVEG" || (foodType == "EGG" && diet == "EGG");

    // Within one meal: raise protein first, then fill calories with the carb item; take calories off the carb item when over.
    private static void Balance(List<Item> items, double kcalTarget, double proteinTarget)
    {
        for (var i = 0; i < 40; i++)
        {
            var kcal = items.Sum(x => x.Kcal);
            var protein = items.Sum(x => x.Protein);
            var proteinItem = items.FirstOrDefault(x => x.Role == Role.Protein && x.CanGrow);
            var carbItem = items.FirstOrDefault(x => x.Role == Role.Carb);

            if (protein < proteinTarget - 4 && proteinItem != null && kcal < kcalTarget + 80)
                proteinItem.Servings += proteinItem.Step;
            else if (kcal < kcalTarget - 60 && carbItem is { CanGrow: true })
                carbItem.Servings += carbItem.Step;
            else if (kcal > kcalTarget + 60 && carbItem is { CanShrink: true })
                carbItem.Servings -= carbItem.Step;
            else
                break;
        }
    }

    // A vegetarian plan often falls short of protein: whey in the evening snack closes the gap.
    private static void TopUpProtein(List<Meal> meals, Dictionary<string, FoodRow> allowed, DietTargets targets)
    {
        if (!allowed.TryGetValue("WHEY_PROTEIN", out var whey))
            return;
        var snack = meals.FirstOrDefault(m => m.Def.Name == "Evening snack");
        if (snack == null)
            return;

        for (var i = 0; i < 2; i++)
        {
            if (meals.Sum(m => m.Items.Sum(x => x.Protein)) >= targets.ProteinG * 0.92)
                break;
            var existing = snack.Items.FirstOrDefault(x => x.Food.Id == whey.Id);
            if (existing == null)
                snack.Items.Add(new Item(whey, 1, Role.Protein));
            else if (existing.CanGrow)
                existing.Servings += existing.Step;
        }
    }

    // Whole day: trim or add carb portions (largest first) until the calories are within 5 percent of the target.
    private static void FitCalories(List<Meal> meals, int kcalTarget)
    {
        for (var i = 0; i < 60; i++)
        {
            var total = meals.Sum(m => m.Items.Sum(x => x.Kcal));
            var carbs = meals.SelectMany(m => m.Items).Where(x => x.Role == Role.Carb).ToList();
            if (total > kcalTarget * 1.05)
            {
                var item = carbs.Where(x => x.CanShrink).OrderByDescending(x => x.Kcal).FirstOrDefault();
                if (item == null)
                    break;
                item.Servings -= item.Step;
            }
            else if (total < kcalTarget * 0.95)
            {
                var item = carbs.Where(x => x.CanGrow).OrderBy(x => x.Kcal).FirstOrDefault();
                if (item == null)
                    break;
                item.Servings += item.Step;
            }
            else
                break;
        }
    }
}
