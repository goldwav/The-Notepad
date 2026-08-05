// SPDX-License-Identifier: MPL-2.0
using System;

namespace TheNotepad.Core
{
    public static class AiEditProposalSafety
    {
        public static bool CanApply(
            string expectedNoteId,
            string expectedDocumentText,
            string expectedContextText,
            int replacementStart,
            int replacementLength,
            string currentNoteId,
            string currentDocumentText)
        {
            if (string.IsNullOrEmpty(expectedNoteId)
                || expectedDocumentText == null
                || expectedContextText == null
                || currentNoteId == null
                || currentDocumentText == null)
            {
                return false;
            }

            if (!string.Equals(expectedNoteId, currentNoteId, StringComparison.Ordinal)
                || !string.Equals(
                    expectedDocumentText,
                    currentDocumentText,
                    StringComparison.Ordinal))
            {
                return false;
            }

            if (replacementStart < 0
                || replacementLength < 0
                || replacementStart > currentDocumentText.Length
                || replacementLength > currentDocumentText.Length - replacementStart)
            {
                return false;
            }

            return string.Equals(
                currentDocumentText.Substring(replacementStart, replacementLength),
                expectedContextText,
                StringComparison.Ordinal);
        }
    }
}
