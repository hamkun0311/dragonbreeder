#if UNITY_EDITOR
using System;
using UnityEngine;

namespace DragonBreeder.Tests
{
    // Emulate the runtime Awake-on-first-activation boundary in an isolated Edit Mode fixture.
    [ExecuteAlways]
    public sealed class ForgeFeedbackActivationProbe : MonoBehaviour
    {
        [NonSerialized] public Action firstActivation;
        [NonSerialized] public int activations;

        private void OnEnable()
        {
            activations++;
            Action callback = firstActivation;
            firstActivation = null;
            callback?.Invoke();
        }
    }
}
#endif
