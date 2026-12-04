using UnityEngine;
using UnityEngine.EventSystems;

namespace RPSClash.UI
{
    /// <summary>
    /// Forwards pointer enter/exit events from a fanned hand card slot to <see cref="ActionCommandDock"/>.
    /// </summary>
    public sealed class CardSlotHoverHandler : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private ActionCommandDock ownerDock;
        [SerializeField] private int slotIndex = -1;

        public void Bind(ActionCommandDock dock, int index)
        {
            ownerDock = dock;
            slotIndex = index;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            ownerDock?.SetHoveredSlot(slotIndex);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            ownerDock?.ClearHoveredSlot(slotIndex);
        }
    }
}
