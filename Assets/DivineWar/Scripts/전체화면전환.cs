using UnityEngine;
using UnityEngine.InputSystem;

static class 전체화면전환
{
    static InputAction 전환입력;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void 초기화()
    {
        전환입력 = new InputAction(type: InputActionType.Button, binding: "<Keyboard>/f11");
        전환입력.performed += 전환;
        전환입력.Enable();
        Application.quitting += 해제;
    }

    static void 전환(InputAction.CallbackContext 입력)
    {
        Screen.fullScreenMode = Screen.fullScreenMode == FullScreenMode.FullScreenWindow
            ? FullScreenMode.MaximizedWindow
            : FullScreenMode.FullScreenWindow;
    }

    static void 해제()
    {
        Application.quitting -= 해제;
        전환입력.Disable();
        전환입력.Dispose();
        전환입력 = null;
    }
}
