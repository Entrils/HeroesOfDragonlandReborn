using UnityEngine;
using UnityEngine.UIElements;

namespace HeroesOfDragonland.UI
{
    // Reuse the scene's existing audio document for the full match settings page.
    // MultiplayerLobbyPanel owns the page, its lifecycle and the local input gate.
    [DisallowMultipleComponent, RequireComponent(typeof(UIDocument))]
    public sealed class AudioSettingsView : MonoBehaviour
    {
        private void OnEnable()
        {
            GetComponent<UIDocument>().rootVisualElement.style.display = DisplayStyle.None;
        }
    }
}
