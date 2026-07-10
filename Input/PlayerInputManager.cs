using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerInputManager : MonoBehaviour
{
    public static PlayerInputManager Instance { get; private set; }

    public bool IsPointerOverUI { get; private set; }

    private PlayerControls controls;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        controls = new PlayerControls();

        controls.Global.Cancel.performed += ctx => EventManager.TriggerCancelIntended();
        controls.Global.Confirm.performed += ctx => EventManager.TriggerConfirmIntended();
        controls.Gameplay.ToggleUIEditMode.performed += ctx => EventManager.TriggerEditModeToggleRequested();

        controls.Global.CameraFocus.performed += ctx =>
        {
            Unit targetUnit = TurnManager.Instance?.currentUnit;
            if (targetUnit != null)
            {
                EventManager.TriggerCameraFocusRequested(targetUnit.GetStateRef().battleID);
            }
        };

        controls.Gameplay.SelectMove.performed += ctx => EventManager.TriggerActionSelectIntended(ActionID.Move);
        controls.Gameplay.SelectAttack.performed += ctx => EventManager.TriggerActionSelectIntended(ActionID.MainHandAttack);
        controls.Gameplay.SelectDash.performed += ctx => EventManager.TriggerActionSelectIntended(ActionID.Dash);
        controls.Gameplay.SelectDefend.performed += ctx => EventManager.TriggerActionSelectIntended(ActionID.Defend);
        controls.Gameplay.SelectDisengage.performed += ctx => EventManager.TriggerActionSelectIntended(ActionID.Disengage);
        controls.Gameplay.SelectPush.performed += ctx => EventManager.TriggerActionSelectIntended(ActionID.Push);
        controls.Gameplay.SelectEndTurn.performed += ctx => EventManager.TriggerActionSelectIntended(ActionID.EndTurn);

        controls.Gameplay.SelectWait.performed += ctx => EventManager.TriggerActionSelectIntended(ActionID.Wait);
        controls.Gameplay.SelectThrow.performed += ctx => EventManager.TriggerActionSelectIntended(ActionID.Throw);
        controls.Gameplay.SelectConsume.performed += ctx => EventManager.TriggerActionSelectIntended(ActionID.Consume);

        controls.Gameplay.OpenCharacterPanel.performed += ctx => EventManager.TriggerCharacterPanelToggleRequested(TurnManager.Instance.currentUnit);

        controls.Gameplay.CycleActiveUnitNext.performed += ctx => TurnManager.Instance.CycleActiveUnit(1);
        controls.Gameplay.CycleActiveUnitPrev.performed += ctx => TurnManager.Instance.CycleActiveUnit(-1);

        controls.Exploration.ToggleGroupMode.performed += ctx => EventManager.TriggerExplorationFormationToggleRequested();

        controls.Exploration.Interact.performed += ctx => ExplorationEvent.TriggerInteractIntended();

        EventManager.OnCancel_LowestPriority += (args) =>
        {
            if (args.Handled) return;

            if (UIManager.Instance != null)
            {
                UIManager.Instance.ShowAsync<SystemMenuController>().Forget();
                args.Handled = true;
            }
        };
    }

    private Vector2 cachedPointerPosition = Vector2.zero;

    private void Update()
    {
        if (UnityEngine.EventSystems.EventSystem.current != null)
        {
            IsPointerOverUI = UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();
        }

        UpdatePointerPositionCache();
    }

    private void OnEnable()
    {
        controls.Enable();
    }

    private void OnDisable()
    {
        controls.Disable();
    }

    private void UpdatePointerPositionCache()
    {
        Vector2 mapPos = controls.Global.PointerPosition.ReadValue<Vector2>();

        if (mapPos == Vector2.zero && Pointer.current != null)
        {
            cachedPointerPosition = Pointer.current.position.ReadValue();
        }
        else
        {
            cachedPointerPosition = mapPos;
        }
    }

    public Vector2 GetPointerPosition()
    {
        if (Pointer.current != null)
        {
            return Pointer.current.position.ReadValue();
        }

        return cachedPointerPosition;
        return Vector2.zero;
    }

    public Vector2 GetDirectionalInput()
    {
        return controls.Global.Directional.ReadValue<Vector2>();
    }

    public bool IsShiftHeld()
    {
        return controls.Global.HoldShift.ReadValue<float>() > 0.1f;
    }
}