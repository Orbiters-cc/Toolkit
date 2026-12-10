using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Orbiters.Toolkit.Editor.Photoshoot
{
    public static partial class PhotoshootService
    {
        /// <summary>Called with the posed, turned and framed avatar copy right before it is drawn (null in the editor).</summary>
        internal static Action<GameObject> BeforeRender;
    }
}

#if !UNITY_EDITOR

namespace Orbiters.Toolkit.Editor.Photoshoot
{
    // In a player there are no preview scenes: each session's stage is a scene of its own, and since every camera there
    // draws every loaded scene, only the session drawing now has its scene's objects shown.
    public static partial class PhotoshootService
    {
        private static readonly List<Scene> runtimeScenes = new List<Scene>();
        private static int runtimeSceneCount;

        private static Scene NewRuntimeScene()
        {
            var scene = SceneManager.CreateScene("Orbiters Photoshoot " + (++runtimeSceneCount));
            runtimeScenes.Add(scene);
            return scene;
        }

        private static void CloseRuntimeScene(Scene scene)
        {
            runtimeScenes.Remove(scene);
            hiddenByIsolation.Remove(scene);
            foreach (var root in scene.GetRootGameObjects()) UnityEngine.Object.DestroyImmediate(root);
            SceneManager.UnloadSceneAsync(scene);
        }

        // The objects one session hid of another's, shown again when that one draws.
        private static readonly Dictionary<Scene, List<GameObject>> hiddenByIsolation = new Dictionary<Scene, List<GameObject>>();

        private static void IsolateScene(Scene scene)
        {
            runtimeScenes.RemoveAll(s => !s.IsValid() || !s.isLoaded);
            if (hiddenByIsolation.TryGetValue(scene, out var own))
            {
                foreach (var go in own) if (go != null) go.SetActive(true);
                hiddenByIsolation.Remove(scene);
            }
            foreach (var other in runtimeScenes)
            {
                if (other == scene) continue;
                foreach (var root in other.GetRootGameObjects())
                {
                    if (!root.activeSelf) continue;
                    root.SetActive(false);
                    if (!hiddenByIsolation.TryGetValue(other, out var list)) hiddenByIsolation[other] = list = new List<GameObject>();
                    list.Add(root);
                }
            }
        }
    }
}
#endif
