// ============================================================================
// Purpose:  Walks a session's prompt order once, presenting a prompt again after
//           a take that must be retaken
// Layer:    R5Recorder.Core
// Owns:     PromptQueue (class)
// Depends:  Prompt
// ============================================================================
using System.Collections.Generic;

namespace R5Recorder
{
    public sealed class PromptQueue
    {
        readonly IReadOnlyList<Prompt> _order;
        int _index;

        public PromptQueue(IReadOnlyList<Prompt> order) => _order = order;

        public IReadOnlyList<Prompt> Order => _order;

        // Null once every prompt has been presented.
        public Prompt Current => _index < _order.Count ? _order[_index] : null;

        public int Position => _index + 1;
        public int Count => _order.Count;
        public bool Finished => _index >= _order.Count;

        public void After(bool presentAgain)
        {
            if (!presentAgain && !Finished)
                _index++;
        }
    }
}
