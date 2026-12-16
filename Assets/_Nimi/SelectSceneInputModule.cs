using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

public sealed class SelectSceneInputModule : InputSystemUIInputModule
{
    [SerializeField] private SelectSceneKonamiReward _konamiReward;

    public override void Process()
    {
        bool sendNavigationEvents = eventSystem.sendNavigationEvents;
        bool consumed = _konamiReward != null && _konamiReward.isActiveAndEnabled &&
            _konamiReward.ConsumeNavigation(eventSystem);
        if (!consumed && Gamepad.current?.buttonEast.wasPressedThisFrame == true)
        {
            var menu = FindFirstObjectByType<MeneManager>();
            consumed = menu != null && menu.TryReturnFromStageSelect();
        }
        if (!consumed)
        {
            base.Process();
            return;
        }

        // コマンドや画面切り替えで使った入力を、新しい画面へ送らない。
        eventSystem.sendNavigationEvents = false;
        try
        {
            base.Process();
        }
        finally
        {
            eventSystem.sendNavigationEvents = sendNavigationEvents;
        }
    }
}
