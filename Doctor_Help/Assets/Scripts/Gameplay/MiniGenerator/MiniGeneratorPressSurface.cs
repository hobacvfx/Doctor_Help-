using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DoctorHelp
{
    // Full-screen, transparent raycast target at the back of the minigame Canvas. It is the play surface:
    // presses that reach it were not taken by the Headbar, Exit, Settings or the reward modal drawn above it,
    // and it also keeps every press away from Player_Home below. Each pointer (mouse or finger) reports one
    // down and one up, so holding a finger never repeats a press.
    [DisallowMultipleComponent, RequireComponent(typeof(RectTransform))]
    public sealed class MiniGeneratorPressSurface : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public event Action<int, Vector2> Pressed;
        public event Action<int> Released;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            Pressed?.Invoke(eventData.pointerId, eventData.position);
        }

        // Sent to this surface even when the pointer is released outside it.
        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            Released?.Invoke(eventData.pointerId);
        }
    }
}
