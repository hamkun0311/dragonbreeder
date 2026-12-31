using System;
using System.Collections.Generic;
using System.Linq;
using DragonBreeder.Backend;
using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    public sealed class CurrencyFeedbackPresenter : MonoBehaviour
    {
        public CurrencyRollingNumber goldNumber, rubyNumber;
        public RectTransform goldAnchor, rubyAnchor, spendFallback, rewardFallback, poolRoot;
        public Image sparkTemplate, arrivalTemplate;
        public Sprite[] goldFrames, rubyFrames;
        [Range(.1f, 1.5f)] public float travelSeconds = .5f;
        [Range(.001f, .1f)] public float emissionInterval = .018f;
        [Range(0, 400)] public float curveHeight = 150;
        [Range(1, 24)] public int minimumSparks = 4, maximumSparks = 18;
        [Range(12, 256)] public int poolLimit = 96;
        [Range(.1f, 2)] public float minimumCountSeconds = .3f, maximumCountSeconds = .8f;
        [Range(.05f, .6f)] public float arrivalSeconds = .2f;
        private readonly List<Image> pool = new List<Image>();
        private readonly List<Flight> flights = new List<Flight>();
        private readonly System.Random random = new System.Random();
        private DragonBreederPlayerDataService service;
        private RectTransform root;
        private string account;
        private bool initialized;
        private int modelGold, modelRuby;
        public int ActiveParticles => flights.Count;
        public int ConfirmedChanges { get; private set; }
        public Vector2 LastFrom { get; private set; }
        public Vector2 LastTo { get; private set; }
        private sealed class Flight
        {
            public Image image;
            public Sprite[] frames;
            public Vector2 from, to;
            public Vector2 offset;
            public Vector3 baseScale;
            public float elapsed, duration, delay, bend, scale, alpha;
            public bool arrival;
        }
        private void Awake()
        {
            root = GetComponentInParent<Canvas>().rootCanvas.transform as RectTransform;
            if (sparkTemplate != null) sparkTemplate.gameObject.SetActive(false);
            if (arrivalTemplate != null) arrivalTemplate.gameObject.SetActive(false);
        }
        private void OnEnable()
        {
            CurrencyFlow.Applied += OnChange;
            service = DragonBreederPlayerDataService.Instance;
            if (service != null) service.DataChanged += Synchronize;
        }
        private void Start() => Synchronize();
        private void OnDisable()
        {
            CurrencyFlow.Applied -= OnChange;
            if (service != null) service.DataChanged -= Synchronize;
            Clear(); initialized = false;
        }
        public void Synchronize()
        {
            if (service == null || !service.IsReady || goldNumber == null || rubyNumber == null) return;
            if (!initialized || account != service.Data.PlayFabId || modelGold != service.Data.Gold || modelRuby != service.Data.Ruby)
            {
                Clear(); account = service.Data.PlayFabId; initialized = true;
                modelGold = service.Data.Gold; modelRuby = service.Data.Ruby;
                goldNumber.Snap(modelGold); rubyNumber.Snap(modelRuby);
            }
        }
        private void OnChange(CurrencyFlow.Change change)
        {
            if (service == null || !service.IsReady) return;
            if (!initialized || account != service.Data.PlayFabId) { Synchronize(); return; }
            modelGold = change.goldAfter; modelRuby = change.rubyAfter;
            if (change.goldAfter != change.goldBefore) Play(change.goldBefore, change.goldAfter, goldNumber, goldAnchor, goldFrames, change.origin);
            if (change.rubyAfter != change.rubyBefore)
            {
                var origin = change.codexForms?.Length > 0 && change.rubyAfter > change.rubyBefore ? CodexOrigin(change.codexForms) : change.origin;
                Play(change.rubyBefore, change.rubyAfter, rubyNumber, rubyAnchor, rubyFrames, origin);
            }
        }
        private CurrencyFlow.Origin CodexOrigin(string[] ids)
        {
            var collection = GetComponentInParent<Canvas>().rootCanvas.GetComponent<CollectionScreenController>();
            if (collection != null && collection.screen.activeInHierarchy && !collection.viewer.gameObject.activeInHierarchy)
                foreach (var card in collection.content.GetComponentsInChildren<CollectionCardView>())
                    if (ids.Contains(card.name) && card.GetComponentsInParent<CanvasGroup>().All(g => g.alpha > .01f) && RectTransformUtility.RectangleContainsScreenPoint(collection.scroll.viewport,
                        RectTransformUtility.WorldToScreenPoint(null, card.transform.position))) return CurrencyFlow.Capture(card);
            return CurrencyFlow.Capture(rewardFallback);
        }
        private Vector2 Normalized(RectTransform anchor) => CurrencyFlow.Capture(anchor)?.normalized ?? new Vector2(.5f, .25f);
        private Vector2 Local(Vector2 normalized) => root.rect.min + Vector2.Scale(root.rect.size, normalized);
        private void Play(int before, int after, CurrencyRollingNumber counter, RectTransform header, Sprite[] frames, CurrencyFlow.Origin origin)
        {
            if (counter == null || header == null) return;
            bool gain = after > before;
            long amount = Math.Abs((long)after - before);
            float seconds = Mathf.Clamp(minimumCountSeconds + (float)Math.Log10(amount + 1) * .07f, minimumCountSeconds, Mathf.Max(minimumCountSeconds, maximumCountSeconds));
            counter.AnimateTo(after, seconds, gain ? travelSeconds : 0);
            ConfirmedChanges++;
            var button = origin?.normalized ?? Normalized(gain ? rewardFallback : spendFallback);
            Vector2 from = gain ? button : Normalized(header), to = gain ? Normalized(header) : button;
            LastFrom = from; LastTo = to;
            int count = Mathf.Clamp(minimumSparks + (int)Math.Log10(amount + 1) * 2, minimumSparks, Mathf.Max(minimumSparks, maximumSparks));
            for (int i = 0; i < count; i++)
            {
                float bend = curveHeight * (.6f + (float)random.NextDouble() * .8f) * (i % 2 == 0 ? 1 : -1);
                float size = .7f + (float)random.NextDouble() * .65f;
                for (int trail = 0; trail < 3; trail++) Spawn(false, frames, from, to, i * emissionInterval + trail * .025f,
                    travelSeconds, bend, size * (1 - trail * .22f), trail == 0 ? 1 : trail == 1 ? .32f : .12f);
            }
            Spawn(true, frames, to, to, travelSeconds, arrivalSeconds, 0, 1.5f, .9f);
        }
        private void Spawn(bool arrival, Sprite[] frames, Vector2 from, Vector2 to, float delay, float duration, float bend, float scale, float alpha)
        {
            var template = arrival ? arrivalTemplate : sparkTemplate;
            if (template == null || frames == null || frames.Length == 0 || flights.Count >= poolLimit) return;
            Image image = pool.FirstOrDefault(i => !i.gameObject.activeSelf);
            if (image == null)
            {
                if (pool.Count >= poolLimit) return;
                image = Instantiate(template, poolRoot); image.name = "CurrencySpark (pooled)"; image.raycastTarget = false; pool.Add(image);
            }
            image.rectTransform.sizeDelta = template.rectTransform.rect.size;
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(.5f, .5f);
            image.gameObject.SetActive(true); image.color = new Color(template.color.r, template.color.g, template.color.b, 0);
            flights.Add(new Flight { image = image, frames = frames, from = from, to = to, delay = delay,
                duration = Mathf.Max(.01f, duration), bend = bend, scale = scale, alpha = alpha * template.color.a,
                baseScale = template.rectTransform.localScale, offset = template.rectTransform.anchoredPosition, arrival = arrival });
        }
        private void Update() => Tick(Time.unscaledDeltaTime);
        public void Tick(float delta)
        {
            for (int i = flights.Count - 1; i >= 0; i--)
            {
                var f = flights[i]; f.elapsed += delta;
                float u = (f.elapsed - f.delay) / f.duration;
                if (u < 0) continue;
                if (u >= 1) { f.image.gameObject.SetActive(false); flights.RemoveAt(i); continue; }
                float t = u * u * (3 - 2 * u);
                var start = Local(f.from); var end = Local(f.to);
                Vector2 point = Vector2.Lerp(start, end, t);
                if (!f.arrival) point.x += Mathf.Sin(t * Mathf.PI) * f.bend;
                f.image.rectTransform.position = root.TransformPoint(point + f.offset);
                f.image.rectTransform.localScale = f.baseScale * f.scale * (f.arrival ? 1 + u : 1);
                f.image.sprite = f.frames[Mathf.FloorToInt(f.elapsed * 20) % f.frames.Length];
                var c = f.image.color; c.a = f.alpha * (f.arrival ? Mathf.Sin(u * Mathf.PI) : Mathf.Min(1, u * 12) * Mathf.Min(1, (1 - u) * 12)); f.image.color = c;
            }
        }
        public void Clear()
        {
            foreach (var f in flights) if (f.image != null) f.image.gameObject.SetActive(false);
            flights.Clear();
            if (goldNumber != null) goldNumber.Snap(modelGold);
            if (rubyNumber != null) rubyNumber.Snap(modelRuby);
        }
        private void OnApplicationPause(bool paused) { if (paused) Clear(); }
    }
}
