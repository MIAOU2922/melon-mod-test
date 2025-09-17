using MelonLoader;
using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.Reflection;
using System.Collections.Generic;
using System.IO;

namespace TestMod
{
    public static class BuildInfo
    {
        public const string Name = "TestMod mechabelum"; // Name of the Mod.  (MUST BE SET)
        public const string Description = "Mod for mechabelum Testing"; // Description for the Mod.  (Set as null if none)
        public const string Author = "MIAOU"; // Author of Mod.  (MUST BE SET)
        public const string Company = null; // Company that made the Mod.  (Set as null if none)
        public const string Version = "1.0.0"; // Version of the Mod.  (MUST BE SET)
        public const string DownloadLink = null; // Download Link for the Mod.  (MUST BE SET)
    }

    public class TestMod : MelonMod
    {
        // UI state
        private bool showMeta = false;
        private Vector2 metaScroll = Vector2.zero;
        private Rect buttonRect = new Rect(10, 100, 220, 60);

        // foldout state for scenes
        private List<bool> buildSceneFoldouts = new List<bool>();
        private List<bool> loadedSceneFoldouts = new List<bool>();

        // Scenes this mod loaded (so we can safely unload them)
        private HashSet<string> modLoadedScenePaths = new HashSet<string>();

        public override void OnInitializeMelon() {
            //MelonLogger.Msg("OnApplicationStart");
        }

        public override void OnLateInitializeMelon() // Runs after OnApplicationStart.
        {
            //MelonLogger.Msg("OnApplicationLateStart");
        }

        public override void OnSceneWasLoaded(int buildindex, string sceneName) // Runs when a Scene has Loaded and is passed the Scene's Build Index and Name.
        {
            //MelonLogger.Msg("OnSceneWasLoaded: " + buildindex.ToString() + " | " + sceneName);
        }

        public override void OnSceneWasInitialized(int buildindex, string sceneName) // Runs when a Scene has Initialized and is passed the Scene's Build Index and Name.
        {
            //MelonLogger.Msg("OnSceneWasInitialized: " + buildindex.ToString() + " | " + sceneName);
        }

        public override void OnSceneWasUnloaded(int buildIndex, string sceneName) {
            //MelonLogger.Msg("OnSceneWasUnloaded: " + buildIndex.ToString() + " | " + sceneName);
        }

        public override void OnUpdate() // Runs once per frame.
        {
            //MelonLogger.Msg("OnUpdate");
        }

        public override void OnFixedUpdate() // Can run multiple times per frame. Mostly used for Physics.
        {
            //MelonLogger.Msg("OnFixedUpdate");
        }

        public override void OnLateUpdate() // Runs once per frame after OnUpdate and OnFixedUpdate have finished.
        {
            //MelonLogger.Msg("OnLateUpdate");
        }

        private void EnsureFoldoutLists()
        {
            int buildCount = SceneManager.sceneCountInBuildSettings;
            while (buildSceneFoldouts.Count < buildCount) buildSceneFoldouts.Add(false);
            while (buildSceneFoldouts.Count > buildCount) buildSceneFoldouts.RemoveAt(buildSceneFoldouts.Count - 1);

            int loadedCount = SceneManager.sceneCount;
            while (loadedSceneFoldouts.Count < loadedCount) loadedSceneFoldouts.Add(false);
            while (loadedSceneFoldouts.Count > loadedCount) loadedSceneFoldouts.RemoveAt(loadedSceneFoldouts.Count - 1);
        }

        private void DrawTransformHierarchy(Transform t, int indent)
        {
            string prefix = new string(' ', Mathf.Clamp(indent * 2, 0, 200));
            GUILayout.Label(prefix + t.name);
            for (int i = 0; i < t.childCount; i++)
                DrawTransformHierarchy(t.GetChild(i), indent + 1);
        }

        // GUI-based hierarchy drawer (no GUILayout.BeginArea)
        private void DrawTransformHierarchyGUI(Transform t, int indent, ref float y, float maxWidth, float lineHeight)
        {
            float x = 8 + indent * 12;
            Rect labelRect = new Rect(x, y, maxWidth - x, lineHeight);
            GUI.Label(labelRect, t.name);
            y += lineHeight;
            for (int i = 0; i < t.childCount; i++)
                DrawTransformHierarchyGUI(t.GetChild(i), indent + 1, ref y, maxWidth, lineHeight);
        }

        // Mesure la hauteur (en pixels) d'une hiérarchie de transform sans la dessiner
        private float MeasureTransformHeight(Transform t, int indent, float lineHeight)
        {
            float h = lineHeight; // la ligne pour ce transform
            for (int i = 0; i < t.childCount; i++)
                h += MeasureTransformHeight(t.GetChild(i), indent + 1, lineHeight);
            return h;
        }

        // Safe retrieval of root GameObjects for a Scene:
        private GameObject[] GetRootGameObjectsSafe(Scene scene)
        {
            // Try direct no-arg method via reflection (works if available at runtime)
            var sceneType = typeof(Scene);
            var miNoArg = sceneType.GetMethod("GetRootGameObjects", System.Type.EmptyTypes);
            if (miNoArg != null)
            {
                try
                {
                    var res = miNoArg.Invoke(scene, null);
                    if (res is GameObject[] arr0) return arr0;
                }
                catch { /* ignore and try next */ }
            }

            // Try overload that fills a List<GameObject>
            var listType = typeof(System.Collections.Generic.List<GameObject>);
            var miList = sceneType.GetMethod("GetRootGameObjects", new[] { listType });
            if (miList != null)
            {
                try
                {
                    var list = new List<GameObject>();
                    miList.Invoke(scene, new object[] { list });
                    return list.ToArray();
                }
                catch { /* ignore and fallback */ }
            }

            // Final fallback: find all GameObjects and pick root objects that belong to the scene
            try
            {
                // 1) Try Resources.FindObjectsOfTypeAll(typeof(GameObject))
                var miRes = typeof(Resources).GetMethod("FindObjectsOfTypeAll", new[] { typeof(System.Type) });
                if (miRes != null)
                {
                    var objs = miRes.Invoke(null, new object[] { typeof(GameObject) }) as Object[];
                    if (objs != null)
                    {
                        var roots = new List<GameObject>();
                        foreach (var o in objs)
                        {
                            var go = o as GameObject;
                            if (go == null) continue;
                            // robust scene match: compare name, path or buildIndex
                            bool sameScene = false;
                            try
                            {
                                var goScene = go.scene;
                                if (goScene.name == scene.name) sameScene = true;
                                if (!sameScene && !string.IsNullOrEmpty(goScene.path) && goScene.path == scene.path) sameScene = true;
                                if (!sameScene && goScene.buildIndex == scene.buildIndex) sameScene = true;
                            }
                            catch { /* ignore */ }
                            if (!sameScene) continue;
                            try
                            {
                                if (go.transform.parent == null)
                                    roots.Add(go);
                            }
                            catch
                            {
                                // if transform access fails, still consider it
                                try { if (go.transform.parent == null) roots.Add(go); } catch { }
                            }
                        }
                        return roots.ToArray();
                    }
                }
 
                // 2) Try non-generic Object.FindObjectsOfType(Type)
                var miFind = typeof(Object).GetMethod("FindObjectsOfType", new[] { typeof(System.Type) });
                if (miFind != null)
                {
                    var objs2 = miFind.Invoke(null, new object[] { typeof(GameObject) }) as Object[];
                    if (objs2 != null)
                    {
                        var roots2 = new List<GameObject>();
                        foreach (var o in objs2)
                        {
                            var go = o as GameObject;
                            if (go == null) continue;
                            bool sameScene = false;
                            try
                            {
                                var goScene = go.scene;
                                if (goScene.name == scene.name) sameScene = true;
                                if (!sameScene && !string.IsNullOrEmpty(goScene.path) && goScene.path == scene.path) sameScene = true;
                                if (!sameScene && goScene.buildIndex == scene.buildIndex) sameScene = true;
                            }
                            catch { /* ignore */ }
                            if (!sameScene) continue;
                            try
                            {
                                if (go.transform.parent == null)
                                    roots2.Add(go);
                            }
                            catch
                            {
                                try { if (go.transform.parent == null) roots2.Add(go); } catch { }
                            }
                        }
                        return roots2.ToArray();
                    }
                }
            }
            catch
            {
                // ignore and fallback to empty
            }
 
            return new GameObject[0];
        }

        // Try to load a scene additively (path from build settings). Uses reflection fallbacks.
        private bool TryLoadSceneAdditive(string scenePath)
        {
            string sceneName = Path.GetFileNameWithoutExtension(scenePath);

            // si déjà chargée, rien à faire
            try
            {
                var already = SceneManager.GetSceneByPath(scenePath);
                if (already.isLoaded) { modLoadedScenePaths.Add(scenePath); modLoadedScenePaths.Add(sceneName); return true; }
                var byName = SceneManager.GetSceneByName(sceneName);
                if (byName.isLoaded) { modLoadedScenePaths.Add(scenePath); modLoadedScenePaths.Add(sceneName); return true; }
            }
            catch { /* ignore scene queries */ }

            // 1) Essayer l'appel direct (si disponible au runtime)
            try
            {
                SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
                modLoadedScenePaths.Add(scenePath);
                modLoadedScenePaths.Add(sceneName);
                return true;
            }
            catch (MissingMethodException) { /* méthode absente à l'exécution, fallback */ }
            catch (System.Exception ex)
            {
                MelonLogger.Msg($"TryLoadSceneAdditive direct failed: {ex.Message}");
                // continuer sur les fallbacks
            }

            // 2) Reflection - rechercher une méthode appropriée
            try
            {
                var smType = typeof(SceneManager);
                var methods = smType.GetMethods(BindingFlags.Public | BindingFlags.Static);
                // Priorité : LoadSceneAsync(string, LoadSceneMode) ou LoadScene(string, LoadSceneMode)
                foreach (var mi in methods)
                {
                    if (mi.Name != "LoadSceneAsync" && mi.Name != "LoadScene") continue;
                    var pars = mi.GetParameters();
                    if (pars.Length == 2 && pars[0].ParameterType == typeof(string))
                    {
                        // second param peut être the enum type for LoadSceneMode (may differ at runtime) -> create value 1 (Additive)
                        var enumType = pars[1].ParameterType;
                        object enumVal = null;
                        try
                        {
                            enumVal = System.Enum.ToObject(enumType, 1); // Additive == 1 normally
                        }
                        catch
                        {
                            // fallback: try to parse by name
                            try { enumVal = System.Enum.Parse(enumType, "Additive"); } catch { enumVal = null; }
                        }

                        if (enumVal != null)
                        {
                            try
                            {
                                mi.Invoke(null, new object[] { sceneName, enumVal });
                                modLoadedScenePaths.Add(scenePath);
                                modLoadedScenePaths.Add(sceneName);
                                return true;
                            }
                            catch (System.Exception invokeEx)
                            {
                                MelonLogger.Msg($"Reflection invoke {mi.Name} failed: {invokeEx.Message}");
                                // essayer la suite
                            }
                        }
                    }
                    else if (pars.Length == 1 && pars[0].ParameterType == typeof(string))
                    {
                        // méthode LoadScene(string)
                        try
                        {
                            mi.Invoke(null, new object[] { sceneName });
                            modLoadedScenePaths.Add(scenePath);
                            modLoadedScenePaths.Add(sceneName);
                            return true;
                        }
                        catch (System.Exception invokeEx)
                        {
                            MelonLogger.Msg($"Reflection invoke {mi.Name}(string) failed: {invokeEx.Message}");
                        }
                    }
                }
            }
            catch (System.Exception ex)
            {
                MelonLogger.Msg($"TryLoadSceneAdditive reflection failed: {ex.Message}");
            }

            MelonLogger.Msg($"TryLoadSceneAdditive: unable to load {scenePath} / {sceneName}");
            return false;
        }

        // Try to unload a scene asynchronously by name or path
        private bool TryUnloadSceneAsync(string sceneNameOrPath)
        {
            try
            {
                var smType = typeof(SceneManager);
                var miUnload = smType.GetMethod("UnloadSceneAsync", new[] { typeof(string) });
                if (miUnload != null)
                {
                    miUnload.Invoke(null, new object[] { sceneNameOrPath });
                    modLoadedScenePaths.Remove(sceneNameOrPath);
                    return true;
                }

                // Try by build index (if path contains / we can get name)
                var miUnloadByIndex = smType.GetMethod("UnloadSceneAsync", new[] { typeof(int) });
                if (miUnloadByIndex != null)
                {
                    // try find scene by path -> name -> build index
                    string name = Path.GetFileNameWithoutExtension(sceneNameOrPath);
                    for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
                    {
                        var path = SceneUtility.GetScenePathByBuildIndex(i);
                        var nm = Path.GetFileNameWithoutExtension(path);
                        if (nm == name || path == sceneNameOrPath)
                        {
                            miUnloadByIndex.Invoke(null, new object[] { i });
                            modLoadedScenePaths.Remove(sceneNameOrPath);
                            return true;
                        }
                    }
                }
            }
            catch { }
            return false;
        }

        public override void OnGUI() // Can run multiple times per frame. Mostly used for Unity's IMGUI.
        {
            int buttonWidth = 220;
            int buttonHeight = 60;
            // position en haut à gauche, 100 px plus bas
            buttonRect = new Rect(10, 100, buttonWidth, buttonHeight);

            GUIStyle style = new GUIStyle();
            if (GUI.skin != null && GUI.skin.button != null)
            {
                style.normal.background = GUI.skin.button.normal.background;
                style.hover.background = GUI.skin.button.hover.background;
                style.active.background = GUI.skin.button.active.background;
                style.onNormal.background = GUI.skin.button.onNormal.background;
                style.onHover.background = GUI.skin.button.onHover.background;
                style.onActive.background = GUI.skin.button.onActive.background;

                style.font = GUI.skin.button.font;
                style.padding = GUI.skin.button.padding;
                style.margin = GUI.skin.button.margin;
                style.border = GUI.skin.button.border;
            }
            style.fontSize = 16;
            style.alignment = TextAnchor.MiddleCenter;

            if (GUI.Button(buttonRect, showMeta ? "Fermer Hiérarchie" : "Ouvrir Hiérarchie", style))
            {
                showMeta = !showMeta;
                MelonLogger.Msg(showMeta ? "Ouverture de la hiérarchie des scènes" : "Fermeture de la hiérarchie des scènes");
            }

            if (showMeta)
            {
                EnsureFoldoutLists();

                // fenêtre à droite du bouton
                Rect metaRect = new Rect(buttonRect.x + buttonWidth + 10, buttonRect.y, 640, 420);
                GUI.Box(metaRect, "Hiérarchie des scènes");

                Rect inner = new Rect(metaRect.x + 8, metaRect.y + 22, metaRect.width - 16, metaRect.height - 30);

                // Build a manual scrollable area using GUI (avoids GUILayout.BeginArea)
                GUI.BeginGroup(inner);
                float localWidth = inner.width;
                float lineHeight = 18f;
                float y = 0f;

                // Manual scroll handling (no BeginScrollView)
                // Compute mouse position relative to inner group
                Event e = Event.current;
                Vector2 localMouse = e.mousePosition - new Vector2(inner.x, inner.y);
                // Adjust scroll with mouse wheel when mouse is over the area
                if (e.type == EventType.ScrollWheel && localMouse.x >= 0 && localMouse.y >= 0 && localMouse.x <= inner.width && localMouse.y <= inner.height)
                {
                    metaScroll.y += e.delta.y * 20f;
                    e.Use();
                }

                // Première passe : mesurer la hauteur totale du contenu (ne PAS dessiner)
                int buildCount = SceneManager.sceneCountInBuildSettings;
                int loadedCount = SceneManager.sceneCount;

                y = 0f;
                y += lineHeight; // titre "Scènes (Build Settings)"
                for (int i = 0; i < buildCount; i++)
                {
                    y += lineHeight; // ligne de la scène
                    if (i < buildSceneFoldouts.Count && buildSceneFoldouts[i])
                    {
                        y += lineHeight; // path
                        Scene scene = SceneManager.GetSceneByBuildIndex(i);
                        if (scene.isLoaded)
                        {
                            y += lineHeight; // "(Chargée) Root GameObjects:"
                            var roots = GetRootGameObjectsSafe(scene);
                            foreach (var go in roots)
                                y += MeasureTransformHeight(go.transform, 2, lineHeight);
                        }
                        else
                        {
                            y += lineHeight; // "(Non chargée)"
                        }
                    }
                }

                y += 8;

                y += lineHeight; // titre "Scènes chargées"
                for (int s = 0; s < loadedCount; s++)
                {
                    y += lineHeight; // ligne de la scène chargée
                    if (s < loadedSceneFoldouts.Count && loadedSceneFoldouts[s])
                    {
                        var scene = SceneManager.GetSceneAt(s);
                        var roots = GetRootGameObjectsSafe(scene);
                        if (roots.Length == 0) y += lineHeight;
                        foreach (var go in roots)
                            y += MeasureTransformHeight(go.transform, 1, lineHeight);
                    }
                }

                y += 10;
                GUI.Label(new Rect(0, y, localWidth, lineHeight), $"Screen: {Screen.width}x{Screen.height}");
                y += lineHeight;

                // content height computed in y
                float contentHeight = y;

                // clamp scroll
                float maxScroll = Mathf.Max(0f, contentHeight - inner.height);
                if (metaScroll.y < 0f) metaScroll.y = 0f;
                if (metaScroll.y > maxScroll) metaScroll.y = maxScroll;

                // Draw the content again offset by -metaScroll (we already computed layout above, but to keep code simple we draw once with offset)
                // We'll use a nested group offset to simulate scrolling.
                GUI.BeginGroup(new Rect(-metaScroll.x, -metaScroll.y, localWidth, contentHeight));

                // Re-draw content (une seule passe de dessin réelle, interactive)
                float yy = 0f;
                GUI.Label(new Rect(0, yy, localWidth, lineHeight), "Scènes (Build Settings):"); yy += lineHeight;
                for (int i = 0; i < buildCount; i++)
                {
                    string path = SceneUtility.GetScenePathByBuildIndex(i);
                    string name = Path.GetFileNameWithoutExtension(path);
                    Rect btnR = new Rect(0, yy, localWidth - 80, lineHeight);
                    if (GUI.Button(btnR, (buildSceneFoldouts[i] ? "▼ " : "▶ ") + $"{i}: {name}"))
                        buildSceneFoldouts[i] = !buildSceneFoldouts[i];

                    // action button (Load/Unload)
                    Rect actionRect = new Rect(localWidth - 72, yy, 68, lineHeight);
                    Scene buildScene = SceneManager.GetSceneByBuildIndex(i);
                    if (!buildScene.isLoaded)
                    {
                        if (GUI.Button(actionRect, "Load"))
                        {
                            bool ok = TryLoadSceneAdditive(path);
                            MelonLogger.Msg(ok ? $"Requested load: {path}" : $"Load failed: {path}");
                        }
                    }
                    else
                    {
                        // if mod loaded it, show Unload
                        bool modLoaded = modLoadedScenePaths.Contains(path);
                        if (modLoaded)
                        {
                            if (GUI.Button(actionRect, "Unload"))
                            {
                                bool ok = TryUnloadSceneAsync(buildScene.name);
                                MelonLogger.Msg(ok ? $"Requested unload: {buildScene.name}" : $"Unload failed: {buildScene.name}");
                            }
                        }
                        else
                        {
                            GUI.Label(actionRect, "Loaded");
                        }
                    }

                    yy += lineHeight;
                    if (buildSceneFoldouts[i])
                    {
                        GUI.Label(new Rect(8, yy, localWidth - 24, lineHeight), $"Path: {path}"); yy += lineHeight;
                        Scene scene = SceneManager.GetSceneByBuildIndex(i);
                        if (scene.isLoaded)
                        {
                            GUI.Label(new Rect(8, yy, localWidth - 24, lineHeight), "(Chargée) Root GameObjects:"); yy += lineHeight;
                            var roots = GetRootGameObjectsSafe(scene);
                            foreach (var go in roots)
                            {
                                DrawTransformHierarchyGUI(go.transform, 2, ref yy, localWidth - 24, lineHeight);
                            }
                        }
                        else
                        {
                            GUI.Label(new Rect(8, yy, localWidth - 24, lineHeight), "(Non chargée)"); yy += lineHeight;
                        }
                    }
                }

                yy += 8;
                GUI.Label(new Rect(0, yy, localWidth, lineHeight), "Scènes chargées:"); yy += lineHeight;
                for (int s = 0; s < loadedCount; s++)
                {
                    Scene scene = SceneManager.GetSceneAt(s);
                    string title = $"{s}: {scene.name} {(scene.isLoaded ? "(loaded)" : "")}";
                    Rect btnR2 = new Rect(0, yy, localWidth - 80, lineHeight);
                    if (GUI.Button(btnR2, (loadedSceneFoldouts[s] ? "▼ " : "▶ ") + title))
                        loadedSceneFoldouts[s] = !loadedSceneFoldouts[s];

                    Rect action2 = new Rect(localWidth - 72, yy, 68, lineHeight);
                    // show unload if this scene was loaded by the mod
                    string scenePathGuess = SceneUtility.GetScenePathByBuildIndex(s);
                    bool modLoaded2 = modLoadedScenePaths.Contains(scenePathGuess) || modLoadedScenePaths.Contains(scene.name);
                    if (modLoaded2)
                    {
                        if (GUI.Button(action2, "Unload"))
                        {
                            TryUnloadSceneAsync(scene.name);
                        }
                    }
                    else
                    {
                        GUI.Label(action2, "");
                    }

                    yy += lineHeight;
                    if (loadedSceneFoldouts[s])
                    {
                        var roots = GetRootGameObjectsSafe(scene);
                        if (roots.Length == 0) { GUI.Label(new Rect(8, yy, localWidth - 24, lineHeight), "(aucun GameObject racine)"); yy += lineHeight; }
                        foreach (var go in roots)
                        {
                            DrawTransformHierarchyGUI(go.transform, 1, ref yy, localWidth - 24, lineHeight);
                        }
                    }
                }

                yy += 10;
                GUI.Label(new Rect(0, yy, localWidth, lineHeight), $"Screen: {Screen.width}x{Screen.height}");
                yy += lineHeight;

                GUI.EndGroup(); // end offset group

                // Draw a simple scrollbar thumb on the right for feedback
                if (contentHeight > inner.height)
                {
                    float trackX = inner.width - 12;
                    Rect track = new Rect(trackX, 0, 12, inner.height);
                    GUI.Box(track, new GUIContent(""));

                    float thumbH = Mathf.Max(20f, inner.height * (inner.height / contentHeight));
                    float thumbY = (metaScroll.y / maxScroll) * (inner.height - thumbH);
                    Rect thumb = new Rect(trackX + 1, thumbY, 10, thumbH);
                    GUI.Box(thumb, new GUIContent(""));
                }

                GUI.EndGroup();
            }
        }
    }
}