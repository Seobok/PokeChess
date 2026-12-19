using System;
using UnityEngine;
namespace PokeChess.Client.UI
{
    public sealed class PokemonCryLibrary : ScriptableObject
    {
        [Serializable] public sealed class Entry { public string pokemonId; public AudioClip clip; public float gain=1f; }
        public Entry[] entries=Array.Empty<Entry>();
        public Entry Find(string id)
        {foreach(var entry in entries)if(entry.pokemonId==id)return entry;return null;}
        public AudioClip Get(string id)=>Find(id)?.clip;
    }
}
