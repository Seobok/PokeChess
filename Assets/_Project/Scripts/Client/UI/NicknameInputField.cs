using UnityEngine.UI;

namespace PokeChess.Client.UI
{
    public sealed class NicknameInputField : InputField
    {
        protected override void Append(char input)
        {
            // uGUI slices the selection before checking characterLimit. Its internal
            // positions include IME composition, which isn't part of text yet.
            ClampPos(ref m_CaretPosition);
            ClampPos(ref m_CaretSelectPosition);
            if (m_CaretPosition == m_CaretSelectPosition)
            {
                if (characterLimit > 0 && text.Length >= characterLimit) return;
            }
            else if (caretPositionInternal > text.Length || caretSelectPositionInternal > text.Length)
            {
                return;
            }

            base.Append(input);
        }
    }
}
