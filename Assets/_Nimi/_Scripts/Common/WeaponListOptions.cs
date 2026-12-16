using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.InputSystem;
using EnchantmentName = EnchantmentDataBase.EnchantmentName;

/// <summary>装備・合成の一覧に共通する表示順と絞り込みを管理する。</summary>
internal sealed class WeaponListOptions
{
    private static readonly (string Label, Func<WeaponInstance, bool> Matches)[] Filters =
    {
        ("すべて", _ => true),
        ("リーゼロッテ", weapon => weapon.IsLiselotte()),
        ("ヴェルミリオン", weapon => !weapon.IsLiselotte()),
        ("ショートソード", weapon => weapon.WeaponType == WeaponType.sword_Shield),
        ("大剣", weapon => weapon.WeaponType == WeaponType.greatsword),
        ("レイピア", weapon => weapon.WeaponType == WeaponType.rapier),
        ("ヴェルミリオン基本", weapon => weapon.WeaponType == WeaponType.vermilion1),
        ("バーサーカー", weapon => weapon.WeaponType == WeaponType.vermilionBerserker),
        ("ファイター", weapon => weapon.WeaponType == WeaponType.vermilionFighter),
        ("付呪あり", HasEnchantment),
        ("付呪なし", weapon => !HasEnchantment(weapon))
    };

    private readonly List<WeaponInstance> _weapons = new();
    private bool _sortByLevel;
    private bool _ascending;
    private int _filterIndex;

    public int Count => _weapons.Count;

    public string GetControlsText()
    {
        string order = _sortByLevel ? (_ascending ? "Lv昇順" : "Lv降順") : "所持順";
        return $"{InventoryListNavigation.HorizontalHint} L3=付呪Lv合計順 R3=昇降 Back=絞り込み　{order} / {Filters[_filterIndex].Label} ({Count}本)";
    }

    /// <summary>武器一覧を操作できる間だけ、各画面から呼ぶ。</summary>
    public bool ReadInput()
    {
        var pad = Gamepad.current;
        if (pad == null) return false;
        if (pad.selectButton.wasPressedThisFrame)
            _filterIndex = (_filterIndex + 1) % Filters.Length;
        else if (pad.rightStickButton.wasPressedThisFrame)
        {
            _sortByLevel = true;
            _ascending = !_ascending;
        }
        else if (pad.leftStickButton.wasPressedThisFrame)
            _sortByLevel = !_sortByLevel;
        else return false;
        return true;
    }

    public void Rebuild(IReadOnlyList<WeaponInstance> inventory)
    {
        var matches = Filters[_filterIndex].Matches;
        var weapons = inventory.Where(weapon => weapon != null && matches(weapon));
        if (_sortByLevel)
            weapons = _ascending ? weapons.OrderBy(GetTotalLevel) : weapons.OrderByDescending(GetTotalLevel);

        _weapons.Clear();
        _weapons.AddRange(weapons);
    }

    public int IndexOf(WeaponInstance weapon) => _weapons.IndexOf(weapon);

    public WeaponInstance GetWeapon(int index) => index >= 0 && index < Count ? _weapons[index] : null;

    private static bool HasEnchantment(WeaponInstance weapon) => weapon.enchantmentSlots?.Any(IsEnchantment) == true;

    private static bool IsEnchantment(EnchantmentSlot slot) => slot != null && slot.enchantName != EnchantmentName.なし;

    private static long GetTotalLevel(WeaponInstance weapon)
    {
        return weapon.enchantmentSlots?.Where(IsEnchantment).Sum(slot => (long)slot.enchantLevel) ?? 0L;
    }
}
