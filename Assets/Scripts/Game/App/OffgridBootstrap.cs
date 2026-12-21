using UnityEngine;

namespace Offgrid.Game
{
    /// <summary>
    /// Starts OFFGRID AR from any scene. The game builds its scene, UI and AR rig in code, so the
    /// Main scene can stay almost empty and Play mode works straight from a fresh checkout.
    /// </summary>
    public static class OffgridBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (GameApp.I != null) return;
            GameApp.EnsureExists();
        }
    }
}
