using UnityEngine;
using UnityEngine.EventSystems;

namespace RPSClash.UI
{
    /// <summary>
    /// Forwards drag gestures on a hand card slot to <see cref="ActionCommandDock"/>
    /// for drag-to-discard onto the bottom-right discard hub.
    /// </summary>
    public sealed class CardSlotHoverHandler : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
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

        public void OnBeginDrag(PointerEventData eventData)
        {
            ownerDock?.BeginCardDrag(slotIndex, eventData.position, eventData.pressEventCamera);
        }

        public void OnDrag(PointerEventData eventData)
        {
            ownerDock?.UpdateCardDrag(slotIndex, eventData.position, eventData.pressEventCamera);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            ownerDock?.EndCardDrag(slotIndex, eventData.position, eventData.pressEventCamera);
        }
    }
}
