using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class ToggleScript : Toggle
{
    InventoryEquipmentController inventoryEquipmentController;

    protected override void Start()
    {
        inventoryEquipmentController = FindAnyObjectByType<InventoryEquipmentController>();
    }
    public override void OnSubmit(BaseEventData eventData)
    {
        if (!inventoryEquipmentController.CheckWeaponType())
            return;

        base.OnSubmit(eventData);
    }
}