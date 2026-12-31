using System;
using BDSMGame.Core.Poses;
using BDSMGame.Runtime.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BDSMGame.Runtime.Character
{
    public sealed class PoseRigController : MonoBehaviour
    {
        [Serializable]
        public struct PoseEntry
        {
            public PoseId PoseId;
            public PoseProfileData Profile;
            public GameObject Prefab;
        }

        [SerializeField] private GameBootstrap bootstrap;
        [SerializeField] private GameHudController hudController;
        [SerializeField] private PoseEntry[] poseEntries = Array.Empty<PoseEntry>();
        [SerializeField] private GameObject activePoseInstance;
        [SerializeField] private PoseId activePoseId = PoseId.XFrameRestraint;
        [SerializeField] private PoseProfileData activeProfile;

        private bool _hudSubscribed;

        public PoseId ActivePoseId => activePoseId;
        public PoseProfileData ActiveProfile => activeProfile;
        public GameObject ActivePoseInstance => activePoseInstance;

        private void Awake()
        {
            ResolveSceneLinks();
            SubscribeHud();
        }

        private void Start()
        {
            ResolveSceneLinks();
            SubscribeHud();
        }

        private void OnDestroy()
        {
            UnsubscribeHud();
        }

        public void Configure(GameBootstrap bootstrapRef, PoseEntry[] entries, GameObject initialInstance = null)
        {
            UnsubscribeHud();

            bootstrap = bootstrapRef;
            poseEntries = entries ?? Array.Empty<PoseEntry>();
            activePoseInstance = initialInstance != null ? initialInstance : bootstrap?.ActivePoseRoot;

            if (bootstrap != null && bootstrap.ActivePoseProfile != null)
            {
                activeProfile = bootstrap.ActivePoseProfile;
                activePoseId = activeProfile.PoseId;
            }
            else if (poseEntries.Length > 0)
            {
                int idx = FindEntryIndex(activePoseId);
                PoseEntry initial = poseEntries[idx >= 0 ? idx : 0];
                activePoseId = initial.PoseId;
                activeProfile = initial.Profile;
            }

            ResolveSceneLinks();
            SubscribeHud();
        }

        public bool SwitchPose(PoseId targetPose)
        {
            int idx = FindEntryIndex(targetPose);
            if (idx < 0)
            {
                return false;
            }

            PoseEntry entry = poseEntries[idx];
            if (entry.Prefab == null || entry.Profile == null)
            {
                return false;
            }

            ResolveSceneLinks();

            if (activePoseInstance != null && activePoseId == targetPose && activeProfile == entry.Profile)
            {
                activePoseInstance.SetActive(true);
                if (bootstrap != null && (bootstrap.ActivePoseProfile != entry.Profile || bootstrap.ActivePoseRoot != activePoseInstance))
                {
                    bootstrap.RebindPoseRig(entry.Profile, activePoseInstance);
                }
                return true;
            }

            GameObject previous = activePoseInstance;
            Transform parent = previous != null ? previous.transform.parent : null;

            GameObject nextInstance = parent != null
                ? Instantiate(entry.Prefab, parent)
                : Instantiate(entry.Prefab);

            nextInstance.name = entry.Prefab.name;
            nextInstance.SetActive(true);

            // Keep instantiated pose in the controller's scene (important for additive EditMode scene tests).
            if (parent == null && gameObject.scene.IsValid() && nextInstance.scene != gameObject.scene)
            {
                SceneManager.MoveGameObjectToScene(nextInstance, gameObject.scene);
            }

            activePoseInstance = nextInstance;
            activeProfile = entry.Profile;
            activePoseId = entry.PoseId;

            if (previous != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(previous);
                }
                else
                {
                    DestroyImmediate(previous);
                }
            }

            bootstrap?.RebindPoseRig(entry.Profile, activePoseInstance);
            return true;
        }

        private int FindEntryIndex(PoseId poseId)
        {
            if (poseEntries == null)
            {
                return -1;
            }

            for (int i = 0; i < poseEntries.Length; i++)
            {
                if (poseEntries[i].PoseId == poseId)
                {
                    return i;
                }
            }

            return -1;
        }

        private void HandlePoseRequested(PoseId targetPose) => SwitchPose(targetPose);

        private void ResolveSceneLinks()
        {
            if (bootstrap == null)
            {
                bootstrap = GetComponent<GameBootstrap>() ?? FindInScene<GameBootstrap>();
            }

            if (hudController == null)
            {
                hudController = bootstrap != null && bootstrap.Hud != null
                    ? bootstrap.Hud
                    : GetComponent<GameHudController>() ?? FindInScene<GameHudController>();
            }
        }

        private void SubscribeHud()
        {
            if (_hudSubscribed || hudController == null)
            {
                return;
            }

            hudController.OnPoseRequested += HandlePoseRequested;
            _hudSubscribed = true;
        }

        private void UnsubscribeHud()
        {
            if (!_hudSubscribed || hudController == null)
            {
                _hudSubscribed = false;
                return;
            }

            hudController.OnPoseRequested -= HandlePoseRequested;
            _hudSubscribed = false;
        }

        private T FindInScene<T>() where T : Component
        {
            if (!gameObject.scene.IsValid())
            {
                return null;
            }

            GameObject[] roots = gameObject.scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                T found = roots[i].GetComponentInChildren<T>(true);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
