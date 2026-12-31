using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    // Variants are real editable children. Only content and visibility are bound.
    public sealed class AuthoredGraphicStates : MonoBehaviour
    {
        [Serializable] public sealed class State
        {
            public string key;
            public Graphic graphic;
            public bool copyContentSprite;
        }
        public Graphic normal;
        public State[] states = Array.Empty<State>();
        public bool Set(string key)
        {
            var selected = Array.Find(states, state => state.key == key);
            if (normal != null) normal.enabled = selected == null;
            foreach (var state in states) {
                if (state.graphic == null) continue;
                state.graphic.gameObject.SetActive(state == selected);
                if (state != selected) continue;
                if (normal is TMP_Text source && state.graphic is TMP_Text label) label.text = source.text;
                if (state.copyContentSprite && normal is Image sourceImage && state.graphic is Image image) image.sprite = sourceImage.sprite;
            }
            var selectable=normal!=null?normal.GetComponentInParent<Selectable>():null;
            if(selectable!=null && (selectable.targetGraphic==normal || Array.Exists(states,s=>s.graphic==selectable.targetGraphic)))
                selectable.targetGraphic=selected?.graphic??normal;
            return selected != null;
        }
        private void LateUpdate()
        {
            foreach(var state in states) {
                if(state.graphic == null || !state.graphic.gameObject.activeSelf) continue;
                if(normal is TMP_Text source && state.graphic is TMP_Text label && label.text != source.text) label.text=source.text;
                if(state.copyContentSprite && normal is Image sourceImage && state.graphic is Image image) image.sprite=sourceImage.sprite;
            }
        }
        public static bool Apply(Graphic target, string key) => target != null && target.GetComponent<AuthoredGraphicStates>()?.Set(key) == true;
    }
}
