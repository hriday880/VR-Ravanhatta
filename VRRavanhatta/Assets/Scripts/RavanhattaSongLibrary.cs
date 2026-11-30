using System;
using UnityEngine;

namespace VRRavanhatta
{
    public enum MelodyCategory
    {
        Beethoven,
        WesternClassical,
        WesternFolk,
        IndianClassical
    }

    /// <summary>
    /// Full-length curated repertoire (12 multi-phrase pieces across Beethoven, Western Classical,
    /// Western Folk, and Indian Classical/Rajasthani traditions) mapped to the Ravanhatta fingerboard.
    /// </summary>
    public static class RavanhattaSongLibrary
    {
        [Serializable]
        public class MelodyDefinition
        {
            public string id;
            public string title;
            public string composerOrOrigin;
            public MelodyCategory category;
            public float defaultBpm;
            public GajBowController.SongNote[] notes;
        }

        private const float D3 = 147.12f;
        private const float Eb3 = 155.87f;
        private const float E3 = 165.34f;
        private const float F3 = 176.54f;
        private const float Fs3 = 183.90f;
        private const float G3 = 196.16f;
        private const float Gs3 = 207.82f;
        private const float A3 = 220.68f;
        private const float Bb3 = 233.80f;
        private const float B3 = 248.27f;
        private const float C4 = 264.82f;
        private const float Cs4 = 277.18f;
        private const float D4 = 294.24f;
        private const float Ds4 = 311.13f;
        private const float E4 = 330.29f;

        private static GajBowController.SongNote N(
            float dur,
            float hz,
            string lyric,
            int bowDir,
            string finger,
            bool ghungroo = false)
        {
            return new GajBowController.SongNote
            {
                duration = dur,
                hz = hz,
                lyric = lyric,
                bowDir = bowDir,
                finger = finger,
                phraseEndGhungroo = ghungroo
            };
        }

        public static readonly MelodyDefinition[] AllMelodies =
        {
            // 0. Beethoven - Symphony No. 9 Finale ("Ode to Joy", Full A + A' + B Bridge + A'' in G Major)
            new MelodyDefinition
            {
                id = "beethoven_ode_to_joy",
                title = "Ode to Joy (Full A-A'-B-A'')",
                composerOrOrigin = "Ludwig van Beethoven (Sym. No. 9)",
                category = MelodyCategory.Beethoven,
                defaultBpm = 96f,
                notes = new[]
                {
                    // Phrase A
                    N(0.55f, B3,  "Joy",   +1, "Ring"),
                    N(0.55f, B3,  "ful",   -1, "Ring"),
                    N(0.55f, C4,  "joy",   +1, "Middle"),
                    N(0.55f, D4,  "ful",   -1, "Ring"),
                    N(0.55f, D4,  "we",    +1, "Ring"),
                    N(0.55f, C4,  "a-",    -1, "Middle"),
                    N(0.55f, B3,  "-dore", +1, "Index"),
                    N(0.55f, A3,  "Thee",  -1, "Middle"),
                    N(0.55f, G3,  "God",   +1, "Index"),
                    N(0.55f, G3,  "of",    -1, "Index"),
                    N(0.55f, A3,  "glo-",  +1, "Middle"),
                    N(0.55f, B3,  "-ry",   -1, "Ring"),
                    N(0.82f, B3,  "Lord",  +1, "Ring"),
                    N(0.28f, A3,  "of",    -1, "Middle"),
                    N(1.10f, A3,  "love",  +1, "Middle", true),

                    // Phrase A' (repeat cadence)
                    N(0.55f, B3,  "Hearts", -1, "Ring"),
                    N(0.55f, B3,  "un-",    +1, "Ring"),
                    N(0.55f, C4,  "-fold",  -1, "Middle"),
                    N(0.55f, D4,  "like",   +1, "Ring"),
                    N(0.55f, D4,  "flow'rs", -1, "Ring"),
                    N(0.55f, C4,  "be-",    +1, "Middle"),
                    N(0.55f, B3,  "-fore",  -1, "Index"),
                    N(0.55f, A3,  "Thee",   +1, "Middle"),
                    N(0.55f, G3,  "O-",     -1, "Index"),
                    N(0.55f, G3,  "-p'ning", +1, "Index"),
                    N(0.55f, A3,  "to",     -1, "Middle"),
                    N(0.55f, B3,  "the",    +1, "Ring"),
                    N(0.82f, A3,  "sun",    -1, "Middle"),
                    N(0.28f, G3,  "a-",     +1, "Index"),
                    N(1.10f, G3,  "-bove",  -1, "Index", true),

                    // Phrase B Bridge + A'' Finale return
                    N(0.55f, A3,  "Melt",  +1, "Middle"),
                    N(0.55f, A3,  "the",   -1, "Middle"),
                    N(0.55f, B3,  "clouds",-1, "Ring"),
                    N(0.55f, G3,  "of",    +1, "Index"),
                    N(0.55f, A3,  "sin",   -1, "Middle"),
                    N(0.28f, B3,  "and",   +1, "Ring"),
                    N(0.28f, C4,  "sad-",  -1, "Middle"),
                    N(0.55f, B3,  "-ness", +1, "Index"),
                    N(0.55f, G3,  "drive", -1, "Index"),
                    N(0.55f, A3,  "the",   +1, "Middle"),
                    N(0.28f, B3,  "dark",  -1, "Ring"),
                    N(0.28f, C4,  "of",    +1, "Middle"),
                    N(0.55f, B3,  "doubt", -1, "Index"),
                    N(0.55f, A3,  "a-",    +1, "Middle"),
                    N(0.55f, G3,  "-way",  -1, "Index"),
                    N(0.55f, A3,  "Giv-",  +1, "Middle"),
                    N(1.10f, D3,  "-er",   -1, "Index"),

                    N(0.55f, B3,  "Fill",  +1, "Ring"),
                    N(0.55f, B3,  "us",    -1, "Ring"),
                    N(0.55f, C4,  "with",  +1, "Middle"),
                    N(0.55f, D4,  "im-",   -1, "Ring"),
                    N(0.55f, D4,  "-mor-", +1, "Ring"),
                    N(0.55f, C4,  "-tal",  -1, "Middle"),
                    N(0.55f, B3,  "day",   +1, "Index"),
                    N(0.55f, A3,  "day",   -1, "Middle"),
                    N(0.55f, G3,  "in",    +1, "Index"),
                    N(0.55f, G3,  "joy-",  -1, "Index"),
                    N(0.55f, A3,  "-ful",  +1, "Middle"),
                    N(0.55f, B3,  "light", -1, "Ring"),
                    N(0.82f, A3,  "to-",   +1, "Middle"),
                    N(0.28f, G3,  "-day",  -1, "Index"),
                    N(1.40f, G3,  "(Fine)", +1, "Index", true)
                }
            },

            // 1. Beethoven - Fur Elise (Bagatelle No. 25, Full A + A' + B Section in A Minor)
            new MelodyDefinition
            {
                id = "beethoven_fur_elise",
                title = "Fur Elise (Full A + B Theme)",
                composerOrOrigin = "Ludwig van Beethoven (WoO 59)",
                category = MelodyCategory.Beethoven,
                defaultBpm = 88f,
                notes = new[]
                {
                    // Iconic A Motif
                    N(0.32f, E4,  "E5",   +1, "Ring"),
                    N(0.32f, Ds4, "D#5",  -1, "Middle"),
                    N(0.32f, E4,  "E5",   +1, "Ring"),
                    N(0.32f, Ds4, "D#5",  -1, "Middle"),
                    N(0.32f, E4,  "E5",   +1, "Ring"),
                    N(0.32f, B3,  "B4",   -1, "Index"),
                    N(0.32f, D4,  "D5",   +1, "Middle"),
                    N(0.32f, C4,  "C5",   -1, "Index"),
                    N(0.92f, A3,  "A4",   +1, "Middle"),

                    // Cadence 1
                    N(0.34f, E3,  "E4",   -1, "Index"),
                    N(0.34f, A3,  "A4",   +1, "Middle"),
                    N(0.92f, B3,  "B4",   -1, "Ring"),
                    N(0.34f, E3,  "E4",   +1, "Index"),
                    N(0.34f, Gs3, "G#4",  -1, "Middle"),
                    N(0.34f, B3,  "B4",   +1, "Ring"),
                    N(0.96f, C4,  "C5",   -1, "Middle", true),

                    // A' Resolve
                    N(0.34f, E3,  "E4",   +1, "Index"),
                    N(0.32f, E4,  "E5",   -1, "Ring"),
                    N(0.32f, Ds4, "D#5",  +1, "Middle"),
                    N(0.32f, E4,  "E5",   -1, "Ring"),
                    N(0.32f, Ds4, "D#5",  +1, "Middle"),
                    N(0.32f, E4,  "E5",   -1, "Ring"),
                    N(0.32f, B3,  "B4",   +1, "Index"),
                    N(0.32f, D4,  "D5",   -1, "Middle"),
                    N(0.32f, C4,  "C5",   +1, "Index"),
                    N(0.92f, A3,  "A4",   -1, "Middle"),
                    N(0.34f, E3,  "E4",   +1, "Index"),
                    N(0.34f, A3,  "A4",   -1, "Middle"),
                    N(0.34f, B3,  "B4",   +1, "Ring"),
                    N(0.34f, E3,  "E4",   -1, "Index"),
                    N(0.34f, C4,  "C5",   +1, "Middle"),
                    N(0.34f, B3,  "B4",   -1, "Index"),
                    N(1.15f, A3,  "A4",   +1, "Middle", true),

                    // B Section Cantabile
                    N(0.34f, B3,  "B4",   -1, "Index"),
                    N(0.34f, C4,  "C5",   +1, "Middle"),
                    N(0.34f, D4,  "D5",   -1, "Ring"),
                    N(0.88f, E4,  "E5",   +1, "Ring"),
                    N(0.34f, G3,  "G4",   -1, "Index"),
                    N(0.34f, E4,  "E5",   +1, "Ring"),
                    N(0.34f, D4,  "D5",   -1, "Middle"),
                    N(0.88f, C4,  "C5",   +1, "Index"),
                    N(0.34f, F3,  "F4",   -1, "Index"),
                    N(0.34f, D4,  "D5",   +1, "Ring"),
                    N(0.34f, C4,  "C5",   -1, "Middle"),
                    N(0.88f, B3,  "B4",   +1, "Index"),
                    N(0.34f, E3,  "E4",   -1, "Index"),
                    N(0.34f, C4,  "C5",   +1, "Middle"),
                    N(0.34f, B3,  "B4",   -1, "Index"),
                    N(1.40f, A3,  "A4 (Fine)", +1, "Middle", true)
                }
            },

            // 2. Pachelbel - Canon in D (Theme & Flowing Variation)
            new MelodyDefinition
            {
                id = "pachelbel_canon_d",
                title = "Canon in D (Theme & Variation)",
                composerOrOrigin = "Johann Pachelbel",
                category = MelodyCategory.WesternClassical,
                defaultBpm = 76f,
                notes = new[]
                {
                    N(0.95f, Fs3, "F#3", +1, "Index"),
                    N(0.95f, E3,  "E3",  -1, "Index"),
                    N(0.95f, D3,  "D3",  +1, "Index"),
                    N(0.95f, Cs4, "C#4", -1, "Ring"),
                    N(0.95f, B3,  "B3",  +1, "Ring"),
                    N(0.95f, A3,  "A3",  -1, "Middle"),
                    N(0.95f, B3,  "B3",  +1, "Ring"),
                    N(0.95f, Cs4, "C#4", -1, "Ring", true),

                    N(0.75f, D4,  "D4",  +1, "Ring"),
                    N(0.75f, Cs4, "C#4", -1, "Middle"),
                    N(0.75f, B3,  "B3",  +1, "Index"),
                    N(0.75f, A3,  "A3",  -1, "Middle"),
                    N(0.75f, G3,  "G3",  +1, "Index"),
                    N(0.75f, Fs3, "F#3", -1, "Index"),
                    N(0.75f, G3,  "G3",  +1, "Middle"),
                    N(0.90f, A3,  "A3",  -1, "Middle", true),

                    N(0.45f, D4,  "D4",  +1, "Ring"),
                    N(0.45f, B3,  "B3",  -1, "Middle"),
                    N(0.45f, A3,  "A3",  +1, "Index"),
                    N(0.45f, G3,  "G3",  -1, "Index"),
                    N(0.45f, Fs3, "F#3", +1, "Index"),
                    N(0.45f, D3,  "D3",  -1, "Index"),
                    N(0.45f, G3,  "G3",  +1, "Middle"),
                    N(0.45f, A3,  "A3",  -1, "Middle"),
                    N(0.45f, B3,  "B3",  +1, "Ring"),
                    N(0.45f, Cs4, "C#4", -1, "Middle"),
                    N(0.45f, D4,  "D4",  +1, "Ring"),
                    N(0.45f, E4,  "E4",  -1, "Ring"),
                    N(0.65f, D4,  "D4",  +1, "Ring"),
                    N(0.65f, Cs4, "C#4", -1, "Middle"),
                    N(1.55f, D4,  "D4 (Fine)", +1, "Ring", true)
                }
            },

            // 3. Tchaikovsky - Swan Lake Act II Main Theme
            new MelodyDefinition
            {
                id = "tchaikovsky_swan_lake",
                title = "Swan Lake Theme (Act II)",
                composerOrOrigin = "Pyotr Ilyich Tchaikovsky",
                category = MelodyCategory.WesternClassical,
                defaultBpm = 78f,
                notes = new[]
                {
                    N(1.15f, E4,  "E4", +1, "Ring"),
                    N(0.40f, A3,  "A3", -1, "Middle"),
                    N(0.40f, B3,  "B3", +1, "Ring"),
                    N(0.40f, C4,  "C4", -1, "Middle"),
                    N(0.40f, D4,  "D4", +1, "Ring"),
                    N(0.95f, E4,  "E4", -1, "Ring"),
                    N(0.55f, C4,  "C4", +1, "Middle"),
                    N(0.95f, E4,  "E4", -1, "Ring"),
                    N(0.55f, C4,  "C4", +1, "Middle"),
                    N(0.95f, E4,  "E4", -1, "Ring"),
                    N(0.42f, A3,  "A3", +1, "Middle"),
                    N(0.42f, C4,  "C4", -1, "Middle"),
                    N(0.42f, A3,  "A3", +1, "Middle"),
                    N(0.42f, F3,  "F3", -1, "Index"),
                    N(0.95f, C4,  "C4", +1, "Middle"),
                    N(1.25f, A3,  "A3", -1, "Middle", true),

                    N(0.85f, E4,  "E4", +1, "Ring"),
                    N(0.42f, D4,  "D4", -1, "Middle"),
                    N(0.42f, C4,  "C4", +1, "Index"),
                    N(0.42f, B3,  "B3", -1, "Index"),
                    N(0.85f, D4,  "D4", +1, "Ring"),
                    N(0.42f, C4,  "C4", -1, "Middle"),
                    N(0.42f, B3,  "B3", +1, "Index"),
                    N(0.42f, A3,  "A3", -1, "Middle"),
                    N(0.85f, C4,  "C4", +1, "Middle"),
                    N(0.42f, B3,  "B3", -1, "Index"),
                    N(0.42f, A3,  "A3", +1, "Middle"),
                    N(0.42f, Gs3, "G#3", -1, "Index"),
                    N(1.65f, A3,  "A3 (Fine)", +1, "Middle", true)
                }
            },

            // 4. Schubert - Ave Maria (Cantabile)
            new MelodyDefinition
            {
                id = "schubert_ave_maria",
                title = "Ave Maria (Cantabile)",
                composerOrOrigin = "Franz Schubert (D. 839)",
                category = MelodyCategory.WesternClassical,
                defaultBpm = 68f,
                notes = new[]
                {
                    N(1.25f, D4,  "A-ve",  +1, "Ring"),
                    N(0.55f, Cs4, "Ma-",   -1, "Middle"),
                    N(1.15f, D4,  "-ri-",  +1, "Ring"),
                    N(1.30f, E4,  "-a",    -1, "Ring", true),

                    N(0.75f, D4,  "Gra-",  +1, "Ring"),
                    N(0.45f, Cs4, "-ti-",  -1, "Middle"),
                    N(0.45f, B3,  "-a",    +1, "Index"),
                    N(0.85f, A3,  "ple-",  -1, "Middle"),
                    N(1.15f, G3,  "-na",   +1, "Index", true),

                    N(0.75f, Fs3, "Ma-",   -1, "Index"),
                    N(0.45f, G3,  "-ri-",  +1, "Middle"),
                    N(0.75f, A3,  "-a",    -1, "Middle"),
                    N(0.85f, B3,  "gra-",  +1, "Ring"),
                    N(0.55f, A3,  "-ti-",  -1, "Middle"),
                    N(0.55f, G3,  "-a",    +1, "Index"),
                    N(1.10f, Fs3, "ple-",  -1, "Index"),
                    N(1.10f, E3,  "-na",   +1, "Index", true),

                    N(0.75f, A3,  "A-",    -1, "Middle"),
                    N(0.55f, B3,  "-ve",   +1, "Ring"),
                    N(0.85f, Cs4, "Do-",   -1, "Middle"),
                    N(0.95f, D4,  "-mi-",  +1, "Ring"),
                    N(0.55f, B3,  "-nus",  -1, "Index"),
                    N(0.55f, G3,  "te-",   +1, "Index"),
                    N(1.75f, D4,  "-cum",  -1, "Ring", true)
                }
            },

            // 5. Brahms - Lullaby (Wiegenlied Op. 49 No. 4)
            new MelodyDefinition
            {
                id = "brahms_lullaby",
                title = "Brahms' Lullaby (Wiegenlied)",
                composerOrOrigin = "Johannes Brahms (Op. 49/4)",
                category = MelodyCategory.WesternClassical,
                defaultBpm = 76f,
                notes = new[]
                {
                    N(0.42f, G3,  "Lul-",  +1, "Index"),
                    N(0.42f, G3,  "-la-",  -1, "Index"),
                    N(1.15f, B3,  "-by",   +1, "Ring"),
                    N(0.42f, G3,  "and",   -1, "Index"),
                    N(0.42f, G3,  "good-", +1, "Index"),
                    N(1.15f, B3,  "-night", -1, "Ring", true),

                    N(0.42f, G3,  "With",  +1, "Index"),
                    N(0.42f, B3,  "ro-",   -1, "Ring"),
                    N(0.82f, E4,  "-ses",  +1, "Ring"),
                    N(0.75f, D4,  "be-",   -1, "Ring"),
                    N(0.42f, C4,  "-decked", +1, "Middle"),
                    N(0.75f, C4,  "and",   -1, "Middle"),
                    N(1.05f, B3,  "white", +1, "Index", true),

                    N(0.42f, Fs3, "Lay",   -1, "Index"),
                    N(0.42f, G3,  "thee",  +1, "Middle"),
                    N(0.85f, A3,  "down",  -1, "Middle"),
                    N(0.85f, Fs3, "now",   +1, "Index"),
                    N(0.42f, Fs3, "to",    -1, "Index"),
                    N(0.42f, G3,  "rest",  +1, "Middle"),
                    N(1.15f, A3,  "sweet", -1, "Middle", true),

                    N(0.42f, Fs3, "May",   +1, "Index"),
                    N(0.42f, A3,  "thy",   -1, "Middle"),
                    N(0.55f, D4,  "slum-", +1, "Ring"),
                    N(0.45f, C4,  "-bers", -1, "Middle"),
                    N(0.55f, B3,  "be",    +1, "Index"),
                    N(0.85f, D4,  "blest", -1, "Ring"),
                    N(1.45f, G3,  "(Sleep)", +1, "Index", true)
                }
            },

            // 6. Red River Valley (Slow ~80 BPM Chorus - matches GajBowController.RedRiverValleyNotes)
            new MelodyDefinition
            {
                id = "red_river_valley",
                title = "Red River Valley (Chorus ~80 BPM)",
                composerOrOrigin = "Western American Folk Ballad",
                category = MelodyCategory.WesternFolk,
                defaultBpm = 80f,
                notes = GajBowController.RedRiverValleyNotes
            },

            // 7. Amazing Grace (Full Hymn Verse)
            new MelodyDefinition
            {
                id = "amazing_grace",
                title = "Amazing Grace (Full Hymn)",
                composerOrOrigin = "Traditional American Hymn",
                category = MelodyCategory.WesternFolk,
                defaultBpm = 74f,
                notes = new[]
                {
                    N(0.65f, D3,  "A-",    +1, "Index"),
                    N(1.25f, G3,  "-ma-",  -1, "Index"),
                    N(0.42f, B3,  "-zing", +1, "Ring"),
                    N(0.32f, G3,  "grace", -1, "Index"),
                    N(1.25f, B3,  "how",   +1, "Ring"),
                    N(0.65f, A3,  "sweet", -1, "Middle"),
                    N(1.25f, G3,  "the",   +1, "Index"),
                    N(0.65f, E3,  "sound", -1, "Index"),
                    N(1.55f, D3,  "(Ah)",  +1, "Index", true),

                    N(0.65f, D3,  "That",  -1, "Index"),
                    N(1.25f, G3,  "saved", +1, "Index"),
                    N(0.42f, B3,  "a",     -1, "Ring"),
                    N(0.32f, G3,  "wretch", +1, "Index"),
                    N(1.25f, B3,  "like",  -1, "Ring"),
                    N(0.65f, A3,  "me",    +1, "Middle"),
                    N(1.85f, D4,  "(Ah)",  -1, "Ring", true),

                    N(0.65f, B3,  "I",     +1, "Ring"),
                    N(1.25f, D4,  "once",  -1, "Ring"),
                    N(0.42f, B3,  "was",   +1, "Index"),
                    N(0.32f, D4,  "lost",  -1, "Ring"),
                    N(1.25f, B3,  "but",   +1, "Index"),
                    N(0.65f, G3,  "now",   -1, "Index"),
                    N(1.25f, D3,  "am",    +1, "Index"),
                    N(0.45f, E3,  "found", -1, "Index"),
                    N(0.75f, G3,  "was",   +1, "Middle"),
                    N(0.75f, G3,  "blind", -1, "Index"),
                    N(0.75f, E3,  "but",   +1, "Index"),
                    N(1.90f, G3,  "see",   -1, "Index", true)
                }
            },

            // 8. Scarborough Fair (Full English Dorian Ballad)
            new MelodyDefinition
            {
                id = "scarborough_fair",
                title = "Scarborough Fair (Dorian Ballad)",
                composerOrOrigin = "Traditional English Folk",
                category = MelodyCategory.WesternFolk,
                defaultBpm = 82f,
                notes = new[]
                {
                    N(1.10f, D3,  "Are",    +1, "Index"),
                    N(0.55f, D3,  "you",    -1, "Index"),
                    N(1.10f, A3,  "go-",    +1, "Middle"),
                    N(0.55f, A3,  "-ing",   -1, "Middle"),
                    N(0.55f, E3,  "to",     +1, "Index"),
                    N(0.55f, F3,  "Scar-",  -1, "Index"),
                    N(0.55f, E3,  "-bo-",   +1, "Index"),
                    N(1.55f, D3,  "-rough", -1, "Index", true),

                    N(0.55f, A3,  "Pars-",  +1, "Middle"),
                    N(0.55f, C4,  "-ley",   -1, "Middle"),
                    N(1.10f, D4,  "sage",   +1, "Ring"),
                    N(0.55f, C4,  "rose-",  -1, "Middle"),
                    N(0.55f, A3,  "-ma-",   +1, "Middle"),
                    N(0.55f, B3,  "-ry",    -1, "Ring"),
                    N(0.55f, G3,  "and",    +1, "Index"),
                    N(1.65f, A3,  "thyme",  -1, "Middle", true),

                    N(0.55f, D4,  "Re-",    +1, "Ring"),
                    N(0.55f, D4,  "-mem-",  -1, "Ring"),
                    N(0.55f, D4,  "-ber",   +1, "Ring"),
                    N(0.55f, C4,  "me",     -1, "Middle"),
                    N(0.85f, A3,  "to",     +1, "Middle"),
                    N(0.55f, A3,  "one",    -1, "Middle"),
                    N(0.55f, G3,  "who",    +1, "Index"),
                    N(0.55f, F3,  "lives",  -1, "Index"),
                    N(1.10f, E3,  "there",  +1, "Index", true),

                    N(0.55f, D3,  "She",    -1, "Index"),
                    N(0.55f, A3,  "once",   +1, "Middle"),
                    N(0.55f, G3,  "was",    -1, "Index"),
                    N(0.55f, F3,  "true",   +1, "Index"),
                    N(0.55f, E3,  "love",   -1, "Index"),
                    N(1.70f, D3,  "mine",   +1, "Index", true)
                }
            },

            // 9. Greensleeves (Full Renaissance A + B)
            new MelodyDefinition
            {
                id = "greensleeves",
                title = "Greensleeves (Full A + B)",
                composerOrOrigin = "16th C. English Ballad",
                category = MelodyCategory.WesternFolk,
                defaultBpm = 84f,
                notes = new[]
                {
                    N(0.45f, A3,  "A-",    +1, "Middle"),
                    N(0.90f, C4,  "-las",  -1, "Middle"),
                    N(0.45f, D4,  "my",    +1, "Ring"),
                    N(0.68f, E4,  "love",  -1, "Ring"),
                    N(0.26f, E4,  "you",   +1, "Ring"),
                    N(0.45f, D4,  "do",    -1, "Middle"),
                    N(0.90f, B3,  "me",    +1, "Index"),
                    N(0.68f, G3,  "wrong", -1, "Index"),
                    N(0.26f, A3,  "to",    +1, "Middle"),
                    N(0.45f, B3,  "cast",  -1, "Ring"),
                    N(0.90f, C4,  "me",    +1, "Middle"),
                    N(0.45f, A3,  "off",   -1, "Middle"),
                    N(0.68f, A3,  "dis-",  +1, "Middle"),
                    N(0.26f, Gs3, "-cour-", -1, "Index"),
                    N(0.45f, A3,  "-teous-", +1, "Middle"),
                    N(1.30f, B3,  "-ly",   -1, "Index", true),

                    N(0.90f, E4,  "Green-", +1, "Ring"),
                    N(0.68f, E4,  "-sleeves", -1, "Ring"),
                    N(0.26f, D4,  "was",   +1, "Middle"),
                    N(0.45f, C4,  "all",   -1, "Index"),
                    N(0.90f, B3,  "my",    +1, "Index"),
                    N(0.68f, G3,  "joy",   -1, "Index"),
                    N(0.26f, A3,  "Green-", +1, "Middle"),
                    N(0.45f, B3,  "-sleeves", -1, "Ring"),
                    N(0.90f, C4,  "was",   +1, "Middle"),
                    N(0.45f, B3,  "my",    -1, "Index"),
                    N(0.45f, A3,  "de-",   +1, "Middle"),
                    N(0.68f, Gs3, "-light", -1, "Index"),
                    N(0.45f, E3,  "sweet", +1, "Index"),
                    N(0.45f, Gs3, "love",  -1, "Index"),
                    N(1.55f, A3,  "heart", +1, "Middle", true)
                }
            },

            // 10. Kesariya Balam (Padharo Mhare Des - Rajasthani Maand Classical Folk)
            new MelodyDefinition
            {
                id = "kesariya_balam",
                title = "Kesariya Balam (Rajasthani Maand)",
                composerOrOrigin = "Rajasthani Folk & Maand Tradition",
                category = MelodyCategory.IndianClassical,
                defaultBpm = 82f,
                notes = new[]
                {
                    N(0.75f, D3,  "Ke-",   +1, "Index"),
                    N(0.55f, E3,  "-sa-",  -1, "Index"),
                    N(0.85f, Fs3, "-ri-",  +1, "Middle"),
                    N(0.65f, G3,  "-ya",   -1, "Middle"),
                    N(1.25f, A3,  "Ba-",   +1, "Ring"),
                    N(0.95f, A3,  "-lam",  -1, "Ring", true),

                    N(0.55f, G3,  "Aa-",   +1, "Middle"),
                    N(0.55f, A3,  "-vo",   -1, "Ring"),
                    N(0.85f, B3,  "ni",    +1, "Ring"),
                    N(0.65f, A3,  "Pa-",   -1, "Middle"),
                    N(0.75f, G3,  "-dha-", +1, "Index"),
                    N(0.55f, Fs3, "-ro",   -1, "Index"),
                    N(0.65f, E3,  "Mha-",  +1, "Index"),
                    N(1.20f, D3,  "-re",   -1, "Index"),
                    N(1.30f, D3,  "Des",   +1, "Index", true),

                    N(0.65f, A3,  "Pa-",   -1, "Middle"),
                    N(0.55f, B3,  "-dha-", +1, "Ring"),
                    N(0.85f, D4,  "-ro",   -1, "Ring"),
                    N(0.55f, Cs4, "Mha-",  +1, "Middle"),
                    N(0.65f, D4,  "-re",   -1, "Ring"),
                    N(1.15f, E4,  "Des",   +1, "Ring"),
                    N(0.75f, D4,  "Re",    -1, "Ring"),
                    N(0.75f, B3,  "Ke-",   +1, "Index"),
                    N(0.75f, A3,  "-sa-",  -1, "Middle"),
                    N(0.65f, G3,  "-ri-",  +1, "Index"),
                    N(0.65f, Fs3, "-ya",   -1, "Index"),
                    N(0.75f, A3,  "Ba-",   +1, "Middle"),
                    N(0.65f, G3,  "-lam",  -1, "Index"),
                    N(0.75f, Fs3, "Mha-",  +1, "Index"),
                    N(0.65f, E3,  "-re",   -1, "Index"),
                    N(1.70f, D3,  "Des",   +1, "Index", true)
                }
            },

            // 11. Raag Yaman (Kalyan Thaat - Alap & Vilambit Bandish Gat)
            new MelodyDefinition
            {
                id = "raag_yaman_kalyan",
                title = "Raag Yaman (Alap & Bandish Gat)",
                composerOrOrigin = "Hindustani Classical Tradition",
                category = MelodyCategory.IndianClassical,
                defaultBpm = 80f,
                notes = new[]
                {
                    // Alap invocation: Ni-Re-Ga-Ma#-Pa-Dha-Ni-Sa'
                    N(1.15f, D3,  "Sa",   +1, "Index"),
                    N(0.85f, E3,  "Re",   -1, "Index"),
                    N(1.05f, Fs3, "Ga",   +1, "Middle"),
                    N(0.85f, Gs3, "Ma#",  -1, "Middle"),
                    N(1.25f, A3,  "Pa",   +1, "Ring", true),

                    N(0.75f, Fs3, "Ga",   -1, "Index"),
                    N(0.75f, Gs3, "Ma#",  +1, "Middle"),
                    N(0.85f, A3,  "Pa",   -1, "Ring"),
                    N(0.85f, B3,  "Dha",  +1, "Ring"),
                    N(0.85f, Cs4, "Ni",   -1, "Middle"),
                    N(1.35f, D4,  "Sa'",  +1, "Ring", true),

                    // Vilambit Bandish Gat phrase
                    N(0.55f, Cs4, "Ni",   -1, "Middle"),
                    N(0.55f, D4,  "Sa'",  +1, "Ring"),
                    N(0.55f, E4,  "Re'",  -1, "Ring"),
                    N(0.65f, D4,  "Sa'",  +1, "Ring"),
                    N(0.55f, Cs4, "Ni",   -1, "Middle"),
                    N(0.55f, B3,  "Dha",  +1, "Index"),
                    N(0.85f, A3,  "Pa",   -1, "Middle"),

                    N(0.55f, Gs3, "Ma#",  +1, "Index"),
                    N(0.55f, Fs3, "Ga",   -1, "Index"),
                    N(0.55f, E3,  "Re",   +1, "Index"),
                    N(0.55f, Fs3, "Ga",   -1, "Middle"),
                    N(0.55f, Gs3, "Ma#",  +1, "Middle"),
                    N(0.85f, A3,  "Pa",   -1, "Ring"),
                    N(0.55f, Fs3, "Ga",   +1, "Index"),
                    N(0.55f, E3,  "Re",   -1, "Index"),
                    N(1.75f, D3,  "Sa",   +1, "Index", true)
                }
            }
        };

        public static int Count => AllMelodies.Length;

        public static MelodyDefinition GetMelody(int index)
        {
            if (AllMelodies == null || AllMelodies.Length == 0) return null;
            int safe = ((index % AllMelodies.Length) + AllMelodies.Length) % AllMelodies.Length;
            return AllMelodies[safe];
        }

        public static int FindIndexById(string id)
        {
            if (string.IsNullOrEmpty(id)) return 0;
            for (int i = 0; i < AllMelodies.Length; i++)
            {
                if (string.Equals(AllMelodies[i].id, id, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }
            return 0;
        }

        public static float GetTotalDuration(MelodyDefinition m)
        {
            float sum = GajBowController.SongIntroSec + GajBowController.SongTailSec;
            if (m != null && m.notes != null)
            {
                for (int i = 0; i < m.notes.Length; i++)
                {
                    sum += m.notes[i].duration;
                }
            }
            return sum;
        }
    }
}
