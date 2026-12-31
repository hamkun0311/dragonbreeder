using TMPro;
using UnityEngine;

namespace DragonBreeder.Lobby
{
    // Captions are authored TMP objects. Only the selected caption's content is bound.
    public sealed class MenuTabPresentation : MonoBehaviour
    {
        public TMP_Text titleTarget, messageTarget;
        public TMP_Text[] titles, messages;
        public void Select(int index)
        {
            if(titleTarget!=null && titles!=null && index>=0 && index<titles.Length && titles[index]!=null)titleTarget.text=titles[index].text;
            if(messageTarget!=null && messages!=null && index>=0 && index<messages.Length && messages[index]!=null)messageTarget.text=messages[index].text;
        }
    }
}
