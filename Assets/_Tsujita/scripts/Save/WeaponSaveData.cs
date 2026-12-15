using System;
using System.Collections.Generic;

[Serializable]
public class InventorySaveData
{
    public List<WeaponSaveData> weapons = new();
    // 旧セーブ(装備位置が1つだけ)との互換用。今はリーゼロッテの装備位置を書き込み、
    // キャラごとの位置がない旧セーブを読むときにだけ使う。
    public int equipmentIndex;
    // キャラごとに装備している武器の、所持一覧での位置。項目のない旧セーブでは-1になる。
    public int lieselotteEquipmentIndex = -1;
    public int vermilionEquipmentIndex = -1;
}

[Serializable]
public class WeaponSaveData
{
    public string weaponName;
    public List<EnchantmentSaveData> enchantments = new();
}

[Serializable]
public class EnchantmentSaveData
{
    public EnchantmentDataBase.EnchantmentName enchantName;
    public int enchantLevel;
}
