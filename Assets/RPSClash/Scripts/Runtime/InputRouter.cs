using RPSClash.Events;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RPSClash.Runtime
{
    /// <summary>
    /// Single entry point for PlayerInput (Invoke Unity Events). Translates device actions into
    /// gameplay intents so no UI component receives raw input; the flow validates every intent.
    /// </summary>
    public sealed class InputRouter : MonoBehaviour
    {
        [Header("Systems")]
        [SerializeField] private ClashController clashController;

        [Header("Intents")]
        [SerializeField] private CardSlotEventChannelSO onCardPlayRequestedChannel;
        [SerializeField] private GameEventChannelSO onToggleDebugRequestedChannel;

        public void BindReferences(ClashController clash)
        {
            clashController = clash;
        }

        public void BindEventChannels(CardSlotEventChannelSO cardPlayRequestedChannel, GameEventChannelSO toggleDebugRequestedChannel)
        {
            if (cardPlayRequestedChannel != null) onCardPlayRequestedChannel = cardPlayRequestedChannel;
            if (toggleDebugRequestedChannel != null) onToggleDebugRequestedChannel = toggleDebugRequestedChannel;
        }

        public void OnChooseCard1(InputAction.CallbackContext context) => RequestCard(context, 0);
        public void OnChooseCard2(InputAction.CallbackContext context) => RequestCard(context, 1);
        public void OnChooseCard3(InputAction.CallbackContext context) => RequestCard(context, 2);
        public void OnChooseCard4(InputAction.CallbackContext context) => RequestCard(context, 3);
        public void OnChooseCard5(InputAction.CallbackContext context) => RequestCard(context, 4);

        public void OnClashTap(InputAction.CallbackContext context)
        {
            if (clashController != null)
            {
                clashController.OnClashTapInput(context);
            }
        }

        public void OnToggleDebug(InputAction.CallbackContext context)
        {
            if (context.performed)
            {
                onToggleDebugRequestedChannel?.Raise();
            }
        }

        private void RequestCard(InputAction.CallbackContext context, int slotIndex)
        {
            if (context.performed)
            {
                onCardPlayRequestedChannel?.Raise(slotIndex);
            }
        }
    }
}
