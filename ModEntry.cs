
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley.GameData.Machines;

namespace HeavyBatchFurnace;

public sealed class ModEntry : Mod
{
    private const string CoalId = "382";
    private const string GmcmUniqueId = "spacechase0.GenericModConfigMenu";

    private const string VanillaFurnaceId = "(BC)13";
    private const string HeavyFurnaceId = "(BC)HeavyFurnace";

    private static readonly HashSet<string> MetalOreIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "378", // Copper Ore
        "380", // Iron Ore
        "384", // Gold Ore
        "386", // Iridium Ore
        "909"  // Radioactive Ore
    };

    private ModConfig Config = null!;

    public override void Entry(IModHelper helper)
    {
        Config = helper.ReadConfig<ModConfig>();

        helper.Events.Content.AssetRequested += OnAssetRequested;
        helper.Events.GameLoop.GameLaunched += OnGameLaunched;
    }

    private void OnGameLaunched(object? sender, GameLaunchedEventArgs e)
    {
        var gmcm = Helper.ModRegistry.GetApi<IGenericModConfigMenuApi>(GmcmUniqueId);

        if (gmcm is null)
            return;

        gmcm.Register(
            mod: ModManifest,
            reset: () => Config = new ModConfig(),
            save: () =>
            {
                Helper.WriteConfig(Config);
                Helper.GameContent.InvalidateCache("Data/Machines");
            }
        );

        // =========================================
        // HEAVY FURNACE - PENGATURAN LAMA
        // =========================================

        gmcm.AddNumberOption(
            mod: ModManifest,
            getValue: () => Config.RequiredOre,
            setValue: value => Config.RequiredOre = value,
            name: () => "Heavy Furnace: Jumlah Ore",
            tooltip: () => "Jumlah ore untuk satu batch Heavy Furnace.",
            min: 1,
            max: 999,
            interval: 1
        );

        gmcm.AddBoolOption(
            mod: ModManifest,
            getValue: () => Config.RemoveCoalRequirement,
            setValue: value => Config.RemoveCoalRequirement = value,
            name: () => "Heavy Furnace: Hapus Coal",
            tooltip: () => "Menghapus kebutuhan Coal Heavy Furnace."
        );

        gmcm.AddNumberOption(
            mod: ModManifest,
            getValue: () => Config.OutputBars,
            setValue: value => Config.OutputBars = value,
            name: () => "Heavy Furnace: Jumlah Bar",
            tooltip: () => "Jumlah bar yang dihasilkan Heavy Furnace.",
            min: 1,
            max: 200,
            interval: 1
        );

        gmcm.AddBoolOption(
            mod: ModManifest,
            getValue: () => Config.ScaleQuartzProportionally,
            setValue: value => Config.ScaleQuartzProportionally = value,
            name: () => "Heavy Furnace: Lindungi Resep Quartz",
            tooltip: () => "Mempertahankan output Quartz dan Fire Quartz."
        );

        gmcm.AddNumberOption(
            mod: ModManifest,
            getValue: () => (float)Config.ProcessingTimeMultiplier,
            setValue: value => Config.ProcessingTimeMultiplier = Math.Round(value, 2),
            name: () => "Heavy Furnace: Pengali Waktu",
            tooltip: () => "0.5 = dua kali lebih cepat; 1.0 = waktu normal.",
            min: 0.05f,
            max: 2.0f,
            interval: 0.05f,
            formatValue: value => $"{value:0.00}x"
        );

        gmcm.AddNumberOption(
            mod: ModManifest,
            getValue: () => Config.MinimumProcessingMinutes,
            setValue: value => Config.MinimumProcessingMinutes = value,
            name: () => "Heavy Furnace: Menit Minimum",
            tooltip: () => "Durasi minimum proses Heavy Furnace.",
            min: 1,
            max: 240,
            interval: 5
        );

        // =========================================
        // VANILLA FURNACE - PENGATURAN BARU
        // =========================================

        gmcm.AddNumberOption(
            mod: ModManifest,
            getValue: () => Config.FurnaceRequiredOre,
            setValue: value => Config.FurnaceRequiredOre = value,
            name: () => "Furnace Biasa: Jumlah Ore",
            tooltip: () => "Jumlah ore untuk satu batch tungku biasa.",
            min: 1,
            max: 999,
            interval: 1
        );

        gmcm.AddNumberOption(
            mod: ModManifest,
            getValue: () => Config.FurnaceOutputBars,
            setValue: value => Config.FurnaceOutputBars = value,
            name: () => "Furnace Biasa: Jumlah Bar",
            tooltip: () => "Jumlah bar yang dihasilkan tungku biasa.",
            min: 1,
            max: 200,
            interval: 1
        );

        gmcm.AddBoolOption(
            mod: ModManifest,
            getValue: () => Config.FurnaceRemoveCoalRequirement,
            setValue: value => Config.FurnaceRemoveCoalRequirement = value,
            name: () => "Furnace Biasa: Hapus Coal",
            tooltip: () => "Menghapus kebutuhan Coal tungku biasa."
        );
    }

    private void OnAssetRequested(object? sender, AssetRequestedEventArgs e)
    {
        if (!e.NameWithoutLocale.IsEquivalentTo("Data/Machines"))
            return;

        e.Edit(asset =>
        {
            var machines = asset.AsDictionary<string, MachineData>().Data;

            // Heavy Furnace tetap menggunakan pengaturan lamanya.
            if (machines.TryGetValue(HeavyFurnaceId, out MachineData? heavyFurnace) ||
                machines.TryGetValue("HeavyFurnace", out heavyFurnace))
            {
                ApplyHeavyFurnaceSettings(heavyFurnace);
            }

            // Furnace biasa memiliki pengaturan tersendiri.
            if (machines.TryGetValue(VanillaFurnaceId, out MachineData? vanillaFurnace))
            {
                ApplyVanillaFurnaceSettings(vanillaFurnace);
            }
        });
    }

    // =============================================
    // HEAVY FURNACE
    // =============================================

    private void ApplyHeavyFurnaceSettings(MachineData machine)
    {
        if (Config.RemoveCoalRequirement)
            RemoveCoalRequirement(machine);

        if (machine.OutputRules is null)
            return;

        int targetOre = Math.Max(1, Config.RequiredOre);
        int targetOutput = Math.Max(1, Config.OutputBars);

        double timeMultiplier = Math.Clamp(
            Config.ProcessingTimeMultiplier,
            0.01,
            10.0
        );

        int minMinutes = Math.Max(1, Config.MinimumProcessingMinutes);

        foreach (MachineOutputRule rule in machine.OutputRules)
        {
            UpdateAllTriggerCounts(rule, targetOre);

            if (rule.MinutesUntilReady > 0)
            {
                int scaledMinutes = (int)Math.Round(
                    rule.MinutesUntilReady * timeMultiplier
                );

                rule.MinutesUntilReady = Math.Max(minMinutes, scaledMinutes);
            }

            if (rule.OutputItem is null)
                continue;

            foreach (MachineItemOutput output in rule.OutputItem)
            {
                int baseMin = Math.Max(1, output.MinStack);

                if (Config.ScaleQuartzProportionally && baseMin < 5)
                {
                    output.MinStack = baseMin;
                    output.MaxStack = Math.Max(baseMin, output.MaxStack);
                }
                else
                {
                    output.MinStack = targetOutput;
                    output.MaxStack = targetOutput;
                }
            }
        }
    }

    // =============================================
    // VANILLA FURNACE
    // =============================================

    private void ApplyVanillaFurnaceSettings(MachineData machine)
    {
        if (Config.FurnaceRemoveCoalRequirement)
            RemoveCoalRequirement(machine);

        if (machine.OutputRules is null)
            return;

        int targetOre = Math.Max(1, Config.FurnaceRequiredOre);
        int targetOutput = Math.Max(1, Config.FurnaceOutputBars);

        foreach (MachineOutputRule rule in machine.OutputRules)
        {
            // Hanya aturan peleburan metal ore yang diubah.
            // Quartz, Fire Quartz, dan resep lainnya dilewati.
            if (!UpdateMetalOreTriggerCounts(rule, targetOre))
                continue;

            if (rule.OutputItem is null)
                continue;

            foreach (MachineItemOutput output in rule.OutputItem)
            {
                output.MinStack = targetOutput;
                output.MaxStack = targetOutput;
            }
        }
    }

    // =============================================
    // COAL REQUIREMENT
    // =============================================

    private static void RemoveCoalRequirement(MachineData machine)
    {
        object? additionalItems = GetMemberValue(
            machine,
            "AdditionalConsumedItems"
        );

        if (additionalItems is not IList list)
            return;

        for (int i = list.Count - 1; i >= 0; i--)
        {
            object? item = list[i];

            if (item is null)
                continue;

            string? itemId = GetStringMember(item, "ItemId");

            if (string.IsNullOrWhiteSpace(itemId))
                itemId = GetStringMember(item, "Id");

            if (NormalizeObjectId(itemId) == CoalId)
                list.RemoveAt(i);
        }
    }

    // =============================================
    // HEAVY FURNACE TRIGGERS
    // =============================================

    private static void UpdateAllTriggerCounts(
        MachineOutputRule rule,
        int targetOre
    )
    {
        object? triggers = GetMemberValue(rule, "Triggers");

        if (triggers is not IEnumerable enumerable)
            return;

        foreach (object? trigger in enumerable)
        {
            if (trigger is null)
                continue;

            object? currentValue = GetMemberValue(
                trigger,
                "RequiredCount"
            );

            if (currentValue is int current && current > 1)
            {
                SetIntMember(
                    trigger,
                    "RequiredCount",
                    targetOre
                );
            }
        }
    }

    // =============================================
    // VANILLA FURNACE TRIGGERS
    // =============================================

    private static bool UpdateMetalOreTriggerCounts(
        MachineOutputRule rule,
        int targetOre
    )
    {
        object? triggers = GetMemberValue(rule, "Triggers");

        if (triggers is not IEnumerable enumerable)
            return false;

        bool foundMetalOre = false;

        foreach (object? trigger in enumerable)
        {
            if (trigger is null)
                continue;

            string? itemId = GetStringMember(
                trigger,
                "RequiredItemId"
            );

            if (!MetalOreIds.Contains(NormalizeObjectId(itemId)))
                continue;

            foundMetalOre = true;

            SetIntMember(
                trigger,
                "RequiredCount",
                targetOre
            );
        }

        return foundMetalOre;
    }

    // =============================================
    // REFLECTION HELPERS
    // Mendukung Property maupun Field.
    // =============================================

    private static object? GetMemberValue(
        object target,
        string memberName
    )
    {
        Type type = target.GetType();

        PropertyInfo? property = type.GetProperty(
            memberName,
            BindingFlags.Public | BindingFlags.Instance
        );

        if (property is not null)
            return property.GetValue(target);

        FieldInfo? field = type.GetField(
            memberName,
            BindingFlags.Public | BindingFlags.Instance
        );

        return field?.GetValue(target);
    }

    private static string? GetStringMember(
        object target,
        string memberName
    )
    {
        return GetMemberValue(target, memberName) as string;
    }

    private static void SetIntMember(
        object target,
        string memberName,
        int value
    )
    {
        Type type = target.GetType();

        PropertyInfo? property = type.GetProperty(
            memberName,
            BindingFlags.Public | BindingFlags.Instance
        );

        if (property is not null &&
            property.CanWrite &&
            property.PropertyType == typeof(int))
        {
            property.SetValue(target, value);
            return;
        }

        FieldInfo? field = type.GetField(
            memberName,
            BindingFlags.Public | BindingFlags.Instance
        );

        if (field is not null && field.FieldType == typeof(int))
            field.SetValue(target, value);
    }

    private static string NormalizeObjectId(string? itemId)
    {
        if (string.IsNullOrWhiteSpace(itemId))
            return string.Empty;

        itemId = itemId.Trim();

        if (itemId.StartsWith("(O)", StringComparison.OrdinalIgnoreCase))
            return itemId[3..];

        return itemId;
    }
}
