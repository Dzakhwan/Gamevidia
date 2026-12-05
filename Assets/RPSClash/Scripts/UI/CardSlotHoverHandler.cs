using UnityEngine;
using UnityEngine.EventSystems;

namespace RPSClash.UI
{
    /// <summary>
    /// Legacy pointer enter/exit forwarder for a hand card slot.
    /// Hover is now resolved by <see cref="ActionCommandDock"/> via a stable per-frame hit-test against each card's
    /// resting pose, so these callbacks intentionally do nothing (they used to cause flicker when cards popped out
    /// from under the pointer and overlapped neighbours). The component is kept so existing scene references stay valid.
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
        }

        public void OnPointerExit(PointerEventData eventData)
        {
        }
    }
}
