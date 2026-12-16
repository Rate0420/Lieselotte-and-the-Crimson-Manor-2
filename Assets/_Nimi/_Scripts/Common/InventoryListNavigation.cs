using System.Collections.Generic;
using UnityEngine;

/// <summary>一覧内のカーソル移動を、上下1行、左右4行に設定する。</summary>
internal static class InventoryListNavigation
{
    private const int HorizontalStep = 4;
    public static readonly string HorizontalHint = $"左右={HorizontalStep}件移動";

    public static void Apply(IReadOnlyList<InventoryWeponDataView> rows, int visibleCount)
    {
        int last = visibleCount - 1;
        for (int index = 0; index < visibleCount; index++)
        {
            rows[index].Selectable.navigation = new UnityEngine.UI.Navigation
            {
                mode = UnityEngine.UI.Navigation.Mode.Explicit,
                selectOnUp = last > 0 ? rows[index == 0 ? last : index - 1].Selectable : null,
                selectOnDown = last > 0 ? rows[index == last ? 0 : index + 1].Selectable : null,
                selectOnLeft = index > 0 ? rows[Mathf.Max(0, index - HorizontalStep)].Selectable : null,
                selectOnRight = index < last ? rows[Mathf.Min(last, index + HorizontalStep)].Selectable : null
            };
        }
    }
}
