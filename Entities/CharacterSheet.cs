using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

[CreateAssetMenu(fileName = "NewCharacterTemplate", menuName = "Data/Character Template")]
public class CharacterTemplate : ScriptableObject
{
    public int templateID;

    [Header("初始成长")]
    public int initialLevel = 1;

    public int baseExperience = 0;

    [Header("基础属性 (Base Stats)")]
    public int baseStrength;

    public int baseDexterity;
    public int baseConstitution;
    public int baseSpirit;
    public int baseCharisma;
    public int baseArmorClass;

    [Header("行动参数")]
    public int baseMovePoints;

    public int baseActionPoints;
    public int baseBonusActionPoints;
    public int retaliationsPerRound;

    [Header("身份标签")]
    public UnitFaction defaultFaction;

    public UnitController defaultController;
    public ActionID availableActionFlags;

    [Header("初始内容配置")]
    public List<int> InitialFacts;

    public List<int> InitialSpells;
    public List<InventorySlotState> InitialBackpack;

    [Header("美术资产")]
    public Sprite fullBodyPortrait; public Vector2 portraitUIOffset;

    [Header("怪物专用")]
    public int killExperience;

    public LootPool lootPool;
}

[Serializable]
public struct CharacterRuntimeData
{
    public int TemplateID;

    public int Level;
    public int UnspentTalentPoints;
    public int UnspentAttributePoints;

    public UnitFaction Faction;
    public UnitController Controller;

    public int BaseStrength;
    public int BaseDexterity;
    public int BaseConstitution;
    public int BaseSpirit;
    public int BaseCharisma;
    public int BaseArmorClass;

    public int BaseMovePoints;
    public int BaseActionPoints;
    public int BaseBonusActionPoints;
    public int RetaliationsPerRound;

    public ActionID AvailableActionFlags;

    public int KillExperience;

    public FixedList128Bytes<int> Feats;
    public FixedList64Bytes<int> KnownSpells;
    public FixedList128Bytes<InventorySlotState> BackpackSlots;

    public CharacterRuntimeData(CharacterTemplate template)
    {
        TemplateID = template.templateID;

        Level = template.initialLevel;
        UnspentTalentPoints = 0;
        UnspentAttributePoints = 0;

        Faction = template.defaultFaction;
        Controller = template.defaultController;

        BaseStrength = template.baseStrength;
        BaseDexterity = template.baseDexterity;
        BaseConstitution = template.baseConstitution;
        BaseSpirit = template.baseSpirit;
        BaseCharisma = template.baseCharisma;
        BaseArmorClass = template.baseArmorClass;

        BaseMovePoints = template.baseMovePoints;
        BaseActionPoints = template.baseActionPoints;
        BaseBonusActionPoints = template.baseBonusActionPoints;
        RetaliationsPerRound = template.retaliationsPerRound;
        AvailableActionFlags = template.availableActionFlags;

        KillExperience = template.killExperience;

        Feats = new FixedList128Bytes<int>();
        if (template.InitialFacts != null)
        {
            foreach (var fact in template.InitialFacts)
            {
                Feats.Add(fact);
            }
        }

        KnownSpells = new FixedList64Bytes<int>();
        if (template.InitialSpells != null)
        {
            foreach (var spell in template.InitialSpells)
            {
                KnownSpells.Add(spell);
            }
        }

        BackpackSlots = new FixedList128Bytes<InventorySlotState>();
        for (int i = 0; i < template.InitialBackpack.Count && i < BackpackSlots.Length; i++)
        {
            BackpackSlots.Add(template.InitialBackpack[i]);
        }
    }
}