using System;
using UnityEngine;

[CreateAssetMenu(fileName = "ProfanityWordList", menuName = "Game/Room/Profanity Word List")]
public sealed class ProfanityWordList : ScriptableObject
{
    [SerializeField] private string[] _words = Array.Empty<string>();

    public string Mask(string source)
    {
        string result = source ?? string.Empty;
        for (int i = 0; i < _words.Length; i++)
        {
            string word = _words[i];
            if (string.IsNullOrWhiteSpace(word)) continue;
            int index = result.IndexOf(word, StringComparison.OrdinalIgnoreCase);
            while (index >= 0)
            {
                result = result.Remove(index, word.Length).Insert(index, new string('●', word.Length));
                index = result.IndexOf(word, index + word.Length, StringComparison.OrdinalIgnoreCase);
            }
        }
        return result;
    }
}
