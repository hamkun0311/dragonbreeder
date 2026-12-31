// Functional Edit Mode fixtures: no Play Mode, saved UI, player data or transactions.
if (UnityEditor.EditorApplication.isPlaying) throw new System.Exception("Requires Edit Mode");
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var type = typeof(DragonBreeder.Lobby.ForgeResultFeedback);
var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
var textures = new System.Collections.Generic.List<UnityEngine.Texture2D>();
var sprites = new System.Collections.Generic.List<UnityEngine.Sprite>();
try
{
    for (int i = 0; i < 3; i++)
    {
        var texture = new UnityEngine.Texture2D(2, 2);
        textures.Add(texture);
        sprites.Add(UnityEngine.Sprite.Create(texture, new UnityEngine.Rect(0, 0, 2, 2), new UnityEngine.Vector2(.5f, .5f)));
    }
    int cases = 0;
    foreach (bool success in new[] { true, false })
    {
        var root = new UnityEngine.GameObject("FeedbackFixture", typeof(UnityEngine.RectTransform));
        root.SetActive(false);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
        var target = new UnityEngine.GameObject("Target", typeof(UnityEngine.RectTransform));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(target, scene);
        var rest = new UnityEngine.Vector3(13, 29, 0);
        target.transform.localPosition = rest;
        var feedback = root.AddComponent<DragonBreeder.Lobby.ForgeResultFeedback>();
        foreach (bool isSuccess in new[] { true, false })
        {
            var go = new UnityEngine.GameObject("Sequence", typeof(UnityEngine.RectTransform), typeof(UnityEngine.UI.Image));
            go.transform.SetParent(root.transform, false);
            go.SetActive(false);
            var sequence = go.AddComponent<DragonBreeder.PixelFX.PixelFxUiSequence>();
            sequence.frames = sprites.ToArray();
            if (isSuccess) feedback.successPixelFx = sequence;
            else feedback.failurePixelFx = sequence;
        }
        var dim = new UnityEngine.GameObject("Dim", typeof(UnityEngine.RectTransform), typeof(UnityEngine.UI.Image));
        dim.transform.SetParent(root.transform, false);
        feedback.failureDim = dim.GetComponent<UnityEngine.UI.Image>();
        feedback.failureDim.color = new UnityEngine.Color(.1f, .2f, .3f, .6f);
        var probe = root.AddComponent<DragonBreeder.Tests.ForgeFeedbackActivationProbe>();
        probe.firstActivation = () => type.GetMethod("Awake", flags).Invoke(feedback, null);
        feedback.Play(target.transform, success, 123);
        if (probe.activations != 1) throw new System.Exception("Fixture did not exercise first activation");
        if (!(bool)type.GetField("running", flags).GetValue(feedback))
            throw new System.Exception("First activation cancelled playback while the first frame remained visible: " + success);
        var sequenceToPlay = success ? feedback.successPixelFx : feedback.failurePixelFx;
        var image = sequenceToPlay.GetComponent<UnityEngine.UI.Image>();
        if (!sequenceToPlay.gameObject.activeSelf || image.sprite != sprites[0]) throw new System.Exception("Missing first frame");
        var tick = type.GetMethod("Tick", flags | System.Reflection.BindingFlags.Public);
        if (tick == null) throw new System.Exception("Missing deterministic frame advancement");
        float duration = success ? feedback.successDuration : feedback.failureDuration;
        tick.Invoke(feedback, new object[] { duration * .5f });
        if (image.sprite != sprites[1]) throw new System.Exception("Sequence did not advance");
        tick.Invoke(feedback, new object[] { duration * .6f });
        if ((bool)type.GetField("running", flags).GetValue(feedback) || sequenceToPlay.gameObject.activeSelf || feedback.failureDim.gameObject.activeSelf)
            throw new System.Exception("Completed effect was left visible");
        if (target.transform.localPosition != rest) throw new System.Exception("Shake position not restored");
        var canvas = root.GetComponent<UnityEngine.Canvas>();
        if (canvas.overrideSorting || canvas.sortingOrder != 0) throw new System.Exception("Overlay sorting not restored");
        feedback.Play(target.transform, !success);
        tick.Invoke(feedback, new object[] { .05f });
        feedback.Play(target.transform, success);
        if (!(bool)type.GetField("running", flags).GetValue(feedback) || probe.activations != 1) throw new System.Exception("Repeat playback failed");
        if ((success ? feedback.failurePixelFx : feedback.successPixelFx).gameObject.activeSelf) throw new System.Exception("Previous sequence remains visible");
        target.SetActive(false);
        tick.Invoke(feedback, new object[] { .01f });
        if ((bool)type.GetField("running", flags).GetValue(feedback) || sequenceToPlay.gameObject.activeSelf || target.transform.localPosition != rest)
            throw new System.Exception("Hidden target did not clean up");
        target.SetActive(true);
        feedback.enabled = false;
        feedback.Play(target.transform, success);
        if ((bool)type.GetField("running", flags).GetValue(feedback) || feedback.successPixelFx.gameObject.activeSelf || feedback.failurePixelFx.gameObject.activeSelf)
            throw new System.Exception("Disabled controller left a frozen frame");
        cases++;
    }
    return new { passed = true, outcomes = cases, firstActivation = true, frameAdvance = true, repeatPlayback = true, cleanup = true };
}
finally
{
    UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
    foreach (var sprite in sprites) UnityEngine.Object.DestroyImmediate(sprite);
    foreach (var texture in textures) UnityEngine.Object.DestroyImmediate(texture);
}
