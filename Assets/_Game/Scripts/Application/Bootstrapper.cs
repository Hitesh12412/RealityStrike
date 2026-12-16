using UnityEngine;
using UnityEngine.SceneManagement;

namespace RealityStrike.Application
{
    public sealed class Bootstrapper : MonoBehaviour
    {
        public const string Destination = "MainMenu";

        void Start()
        {
            UnityEngine.Application.targetFrameRate = 30;
            SceneManager.LoadSceneAsync(Destination);
        }
    }
}
