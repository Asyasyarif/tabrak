using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace RoadCombat.Presentation
{
    /// <summary>Dev-only uGUI button to switch between isolated spike scenes on device.</summary>
    public sealed class SceneSwitchButton : MonoBehaviour, IPointerDownHandler
    {
        public string otherSceneName;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (string.IsNullOrEmpty(otherSceneName)) return;
            SceneManager.LoadScene(otherSceneName);
        }
    }
}
