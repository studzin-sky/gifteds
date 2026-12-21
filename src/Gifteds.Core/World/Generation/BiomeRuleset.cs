using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Gifteds.Core.World.Generation;

/// <summary>
/// Data-driven, upgradable biome generation ruleset serialized via NativeAOT-safe Source Generators.
/// </summary>
public sealed class BiomeRuleset
{
    [JsonPropertyName("biomeId")]
    public string BiomeId { get; set; } = "valparaiso_port";

    [JsonPropertyName("displayName")]
    public string DisplayName { get; set; } = "Valparaíso Port";

    [JsonPropertyName("ldtkMapPath")]
    public string LdtkMapPath { get; set; } = "Content/Maps/valparaiso_biome.ldtk";

    [JsonPropertyName("roomWidthTiles")]
    public int RoomWidthTiles { get; set; } = 20;

    [JsonPropertyName("roomHeightTiles")]
    public int RoomHeightTiles { get; set; } = 12;

    [JsonPropertyName("mainPathMinRooms")]
    public int MainPathMinRooms { get; set; } = 5;

    [JsonPropertyName("mainPathMaxRooms")]
    public int MainPathMaxRooms { get; set; } = 8;

    [JsonPropertyName("branchRules")]
    public List<BranchRule> BranchRules { get; set; } = [];

    [JsonPropertyName("allowFlipX")]
    public bool AllowFlipX { get; set; } = true;

    [JsonPropertyName("maxConsecutiveSameType")]
    public int MaxConsecutiveSameType { get; set; } = 2;

    [JsonPropertyName("verticalChance")]
    public float VerticalChance { get; set; } = 0.30f;

    [JsonPropertyName("loopChance")]
    public float LoopChance { get; set; } = 0.20f;

    [JsonPropertyName("minEnemiesPerCombatRoom")]
    public int MinEnemiesPerCombatRoom { get; set; } = 1;

    [JsonPropertyName("maxEnemiesPerCombatRoom")]
    public int MaxEnemiesPerCombatRoom { get; set; } = 3;

    [JsonPropertyName("difficultyScalePerDepth")]
    public float DifficultyScalePerDepth { get; set; } = 0.15f;

    public static BiomeRuleset LoadFromFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return CreateValparaisoDefault();
        }

        string json = File.ReadAllText(path);
        return LoadFromJson(json);
    }

    public static BiomeRuleset LoadFromJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new ArgumentException("Biome ruleset JSON content cannot be empty.", nameof(json));
        }

        BiomeRuleset? ruleset = JsonSerializer.Deserialize(json, BiomeJsonContext.Default.BiomeRuleset);
        if (ruleset is null)
        {
            throw new InvalidDataException("Failed to deserialize BiomeRuleset JSON.");
        }

        ruleset.Normalize();
        return ruleset;
    }

    public string ToJson()
    {
        return JsonSerializer.Serialize(this, BiomeJsonContext.Default.BiomeRuleset);
    }

    public void Normalize()
    {
        if (string.IsNullOrWhiteSpace(BiomeId)) BiomeId = "valparaiso_port";
        if (string.IsNullOrWhiteSpace(DisplayName)) DisplayName = BiomeId;
        if (RoomWidthTiles <= 0) RoomWidthTiles = 20;
        if (RoomHeightTiles <= 0) RoomHeightTiles = 12;
        if (MainPathMinRooms < 2) MainPathMinRooms = 2;
        if (MainPathMaxRooms < MainPathMinRooms) MainPathMaxRooms = MainPathMinRooms;
        if (MaxConsecutiveSameType < 0) MaxConsecutiveSameType = 0;
        VerticalChance = Math.Clamp(VerticalChance, 0f, 1f);
        LoopChance = Math.Clamp(LoopChance, 0f, 1f);
        if (MinEnemiesPerCombatRoom < 0) MinEnemiesPerCombatRoom = 0;
        if (MaxEnemiesPerCombatRoom < MinEnemiesPerCombatRoom) MaxEnemiesPerCombatRoom = MinEnemiesPerCombatRoom;
        if (DifficultyScalePerDepth < 0f) DifficultyScalePerDepth = 0f;
        BranchRules ??= [];
    }

    public static BiomeRuleset CreateValparaisoDefault()
    {
        return new BiomeRuleset
        {
            BiomeId = "valparaiso_port",
            DisplayName = "Valparaíso Port",
            LdtkMapPath = "Content/Maps/valparaiso_biome.ldtk",
            RoomWidthTiles = 20,
            RoomHeightTiles = 12,
            MainPathMinRooms = 5,
            MainPathMaxRooms = 8,
            BranchRules =
            [
                new BranchRule
                {
                    RoomType = RoomType.Treasure,
                    MinCount = 1,
                    MaxCount = 2,
                    MinDepth = 1,
                    MaxDepth = 6,
                    Required = true
                }
            ],
            AllowFlipX = true,
            MaxConsecutiveSameType = 2,
            VerticalChance = 0.30f,
            LoopChance = 0.20f,
            MinEnemiesPerCombatRoom = 1,
            MaxEnemiesPerCombatRoom = 3,
            DifficultyScalePerDepth = 0.15f
        };
    }
}

public sealed class BranchRule
{
    [JsonPropertyName("roomType")]
    public RoomType RoomType { get; set; } = RoomType.Treasure;

    [JsonPropertyName("minCount")]
    public int MinCount { get; set; } = 1;

    [JsonPropertyName("maxCount")]
    public int MaxCount { get; set; } = 1;

    [JsonPropertyName("minDepth")]
    public int MinDepth { get; set; } = 1;

    [JsonPropertyName("maxDepth")]
    public int MaxDepth { get; set; } = 6;

    [JsonPropertyName("required")]
    public bool Required { get; set; } = true;
}
