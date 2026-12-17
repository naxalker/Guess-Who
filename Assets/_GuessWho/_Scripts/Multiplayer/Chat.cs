using System;

namespace GuessWho
{
    [Serializable]
    public class ChatMessage
    {
        public string senderId;
        public string type;
        public string text;
    }
}