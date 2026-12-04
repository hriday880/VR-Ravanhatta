using System;
using System.Collections.Generic;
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
    /// Focused 3-song Ravanhatta repertoire ("Happy Birthday", "Shiv Tandav Stotram" and "Bella Ciao")
    /// mapped with exact beat-grid durations, authentic lyrics, and user harmonium Sargam notation.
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
            public int beatsPerBar = 4;
            public float pickupBeats = 0f;
            public GajBowController.SongNote[] notes;
        }

        // Playable D3..F4 Ravanhatta scale (Sa = D3 = 147.12 Hz -> Taar Komal Ga = F4 = 349.23 Hz)
        private const float D3 = 147.12f;   // S  (Sa)
        private const float Eb3 = 155.87f;  // R(K) (Komal Re)
        private const float E3 = 165.34f;   // R  (Shuddha Re)
        private const float F3 = 176.54f;   // G(K) (Komal Ga)
        private const float Fs3 = 183.90f;  // G  (Shuddha Ga)
        private const float G3 = 196.16f;   // m  (Shuddha Ma)
        private const float Gs3 = 207.82f;  // M  (Tiwar Ma)
        private const float A3 = 220.68f;   // P  (Pa)
        private const float Bb3 = 233.80f;  // D(K) (Komal Dha)
        private const float B3 = 248.27f;   // D  (Shuddha Dha)
        private const float C4 = 264.82f;   // N(K) (Komal Ni)
        private const float Cs4 = 277.18f;  // N  (Shuddha Ni)
        private const float D4 = 294.24f;   // S' (High Sa)
        private const float E4 = 330.29f;   // R' (High Re)
        private const float F4 = 349.23f;   // G'(K) (High Komal Ga)

        private static GajBowController.SongNote N(
            float dur,
            float hz,
            string lyric,
            int bowDir,
            string finger,
            bool ghungroo = false,
            string verseLine = null)
        {
            return new GajBowController.SongNote
            {
                duration = dur,
                hz = hz,
                lyric = lyric,
                bowDir = bowDir,
                finger = finger,
                phraseEndGhungroo = ghungroo,
                verseLine = verseLine
            };
        }

        public static readonly MelodyDefinition[] AllMelodies =
        {
            // 0. Happy Birthday (Exact 3/4 Waltz Beat Grid @ 100 BPM: 1 beat = 0.600s, 1-beat pickup)
            new MelodyDefinition
            {
                id = "happy_birthday",
                title = "Happy Birthday",
                composerOrOrigin = "Traditional (G Major, 3/4)",
                category = MelodyCategory.WesternFolk,
                defaultBpm = 100f,
                beatsPerBar = 3,
                pickupBeats = 1f,
                notes = BuildHappyBirthdayNotes()
            },

            // 1. Shiv Tandav Stotram (Exact User Harmonium Sargam Notation, Ravana Tandav Pacing @ 94 BPM / 188 double-time)
            new MelodyDefinition
            {
                id = "shiv_tandav_rudraveena",
                title = "Shiv Tandav Stotram",
                composerOrOrigin = "Ravana — Harmonium Sargam (Ravana Tandav Pace)",
                category = MelodyCategory.IndianClassical,
                defaultBpm = 94f,
                beatsPerBar = 4,
                pickupBeats = 0f,
                notes = BuildShivTandavNotes()
            },

            // 2. Bella Ciao (User Sargam chart, SA = C4 -> A minor, 4/4 @ 120 BPM, 3 verses x 11 bars)
            new MelodyDefinition
            {
                id = "bella_ciao",
                title = "Bella Ciao",
                composerOrOrigin = "Italian Folk — Sargam (A minor, 4/4)",
                category = MelodyCategory.WesternFolk,
                defaultBpm = 120f,
                beatsPerBar = 4,
                pickupBeats = 0f,
                notes = BuildBellaCiaoNotes()
            }
        };

        private static GajBowController.SongNote[] BuildHappyBirthdayNotes()
        {
            const float B = 60f / 100f; // 0.600s exact beat
            const string L1 = "Happy Birthday to you";
            const string L2 = "Happy Birthday dear Friend";
            const string L3 = "Happy Birthday to you!";

            return new[]
            {
                // Pickup (Beat 3)
                N(0.75f * B, D3,  "Hap-",  +1, "Index",  false, L1),
                N(0.25f * B, D3,  "-py",   -1, "Index",  false, L1),
                // Bar 1
                N(1.00f * B, E3,  "Birth-",+1, "Index",  false, L1),
                N(1.00f * B, D3,  "-day",  -1, "Index",  false, L1),
                N(1.00f * B, G3,  "to",    +1, "Middle", false, L1),
                // Bar 2 (2 beats "you" + 1 beat pickup)
                N(2.00f * B, Fs3, "you",   -1, "Middle", true,  L1),
                N(0.75f * B, D3,  "Hap-",  +1, "Index",  false, L1),
                N(0.25f * B, D3,  "-py",   -1, "Index",  false, L1),
                // Bar 3
                N(1.00f * B, E3,  "Birth-",-1, "Index",  false, L1),
                N(1.00f * B, D3,  "-day",  +1, "Index",  false, L1),
                N(1.00f * B, A3,  "to",    -1, "Ring",   false, L1),
                // Bar 4 (2 beats "you" + 1 beat pickup)
                N(2.00f * B, G3,  "you",   +1, "Middle", true,  L1),
                N(0.75f * B, D3,  "Hap-",  -1, "Index",  false, L2),
                N(0.25f * B, D3,  "-py",   +1, "Index",  false, L2),
                // Bar 5
                N(1.00f * B, D4,  "Birth-",-1, "Ring",   false, L2),
                N(1.00f * B, B3,  "-day",  +1, "Ring",   false, L2),
                N(1.00f * B, G3,  "dear",  -1, "Middle", false, L2),
                // Bar 6 (2 beats + 1 beat pickup)
                N(1.00f * B, Fs3, "my",    +1, "Index",  false, L2),
                N(1.00f * B, E3,  "Friend",-1, "Index",  true,  L2),
                N(0.75f * B, C4,  "Hap-",  +1, "Ring",   false, L3),
                N(0.25f * B, C4,  "-py",   -1, "Ring",   false, L3),
                // Bar 7
                N(1.00f * B, B3,  "Birth-",+1, "Ring",   false, L3),
                N(1.00f * B, G3,  "-day",  -1, "Middle", false, L3),
                N(1.00f * B, A3,  "to",    +1, "Ring",   false, L3),
                // Bar 8 (3 beats hold)
                N(3.00f * B, G3,  "you!",  -1, "Middle", true,  L3)
            };
        }

        private static GajBowController.SongNote[] BuildShivTandavNotes()
        {
            const float B = 60f / 94f; // ~0.6383s per beat (188 double-time syllable drive = Ravana Tandav pace)
            const float halfBeat = 0.50f * B;
            const float shortElong = 0.35f * B;
            const float longElong = 0.65f * B; // shortElong + longElong = 1.000 * B exact

            // Sargam aliases from user's chart
            const float m = G3;    // Shuddha Ma
            const float P = A3;    // Pa
            const float DK = Bb3;  // D(K) Komal Dha
            const float Nn = Cs4;  // N Shuddha Ni
            const float S2 = D4;   // S' High Sa
            const float R2 = E4;   // R' High Re
            const float G2K = F4;  // G'(K) High Komal Ga

            var list = new List<GajBowController.SongNote>(280);
            int dir = 1;

            string FingerForHz(float hz)
            {
                if (hz >= S2 - 2f) return "Ring";
                if (hz >= DK - 2f) return "Middle";
                return "Index";
            }

            void Add(float dur, float hz, string syl, string verse, bool ghungroo = false)
            {
                list.Add(N(dur, hz, syl, dir, FingerForHz(hz), ghungroo, verse));
                dir = -dir;
            }

            // Encodes a 16-syllable Stotram line (exact 8.00 beats = 2 bars of 4/4)
            // elongTailStyle: 0 = steady 0.50*B all 16 notes,
            //                 1 = P.m..D(K).P.. (last 4 notes: 0.35, 0.65, 0.35, 0.65 = 2.00*B exact),
            //                 2 = ..G'(K).R'..  (last 2 notes: 0.35, 0.65 = 1.00*B exact)
            void AddLine(string verse, string[] syls, float[] notes16, int elongTailStyle = 0, bool endGhungroo = false)
            {
                int count = Mathf.Min(syls.Length, notes16.Length);
                for (int i = 0; i < count; i++)
                {
                    float dur = halfBeat;
                    if (elongTailStyle == 1 && i >= 12)
                    {
                        dur = (i % 2 == 0) ? shortElong : longElong;
                    }
                    else if (elongTailStyle == 2 && i >= 14)
                    {
                        dur = (i == 14) ? shortElong : longElong;
                    }
                    bool ring = endGhungroo && (i == count - 1);
                    Add(dur, notes16[i], syls[i], verse, ring);
                }
            }

            float[] lineA = { P, P, P, P, P, P, P, P, P, P, P, P, P, m, P, DK };
            float[] lineB = { P, Nn, Nn, Nn, Nn, DK, DK, DK, DK, DK, DK, DK, DK, m, DK, P };
            float[] lineBEnd = { P, Nn, Nn, Nn, Nn, DK, DK, DK, DK, DK, DK, DK, P, m, DK, P };
            float[] lineHigh = { P, Nn, Nn, Nn, Nn, S2, S2, S2, S2, G2K, G2K, G2K, R2, S2, G2K, R2 };
            float[] lineDesc = { Nn, Nn, Nn, Nn, Nn, DK, DK, DK, DK, DK, DK, DK, DK, P, P, P };

            // 1. Jatatavigalajjala pravahapavitasthale
            AddLine(
                "Jatatavigalajjala pravahapavitasthale",
                new[] { "Ja-", "ta-", "ta-", "vi-", "ga-", "laj-", "ja-", "la", "pra-", "va-", "ha-", "pa-", "vi-", "ta-", "stha-", "le" },
                lineA);

            // 2. Galeavalambya lambitam bhujangatungamalikam
            AddLine(
                "Galeavalambya lambitam bhujangatungamalikam",
                new[] { "Ga-", "le-", "va-", "lam-", "bya", "lam-", "bi-", "tam", "bhu-", "jan-", "ga-", "tun-", "ga-", "ma-", "li-", "kam" },
                lineB);

            // 3. Damad damad damaddama ninadavadamarvayam
            AddLine(
                "Damad damad damaddama ninadavadamarvayam",
                new[] { "Da-", "mad", "da-", "mad", "da-", "mad-", "da-", "ma", "ni-", "na-", "da-", "va-", "da-", "mar-", "va-", "yam" },
                lineA);

            // 4. Chakara chandtandavam tanotu nah shivah shivam  (P.m..D(K).P..)
            AddLine(
                "Chakara chandtandavam tanotu nah shivah shivam",
                new[] { "Cha-", "ka-", "ra", "chan-", "da-", "tan-", "da-", "vam", "ta-", "no-", "tu", "nah", "shi-", "vah", "shi-", "vam" },
                lineBEnd, 1, true);

            // 5. Jata kata hasambhrama bhramanilimpanirjhari
            AddLine(
                "Jata kata hasambhrama bhramanilimpanirjhari",
                new[] { "Ja-", "ta", "ka-", "ta", "ha-", "sam-", "bhra-", "ma", "bhra-", "ma-", "ni-", "lim-", "pa-", "nir-", "jha-", "ri" },
                lineA);

            // 6. Vilolavichivalarai virajamanamurdhani
            AddLine(
                "Vilolavichivalarai virajamanamurdhani",
                new[] { "Vi-", "lo-", "la-", "vi-", "chi-", "va-", "la-", "rai", "vi-", "ra-", "ja-", "ma-", "na-", "mur-", "dha-", "ni" },
                lineB);

            // 7. Dhagadhagadhagajjva lalalata pattapavake
            AddLine(
                "Dhagadhagadhagajjva lalalata pattapavake",
                new[] { "Dha-", "ga-", "dha-", "ga-", "dha-", "gaj-", "jva-", "la", "la-", "la-", "ta", "pat-", "ta-", "pa-", "va-", "ke" },
                lineA);

            // 8. Kishora chandrashekhare ratih pratikshanam mama  (P.m..D(K).P..)
            AddLine(
                "Kishora chandrashekhare ratih pratikshanam mama",
                new[] { "Ki-", "sho-", "ra", "chan-", "dra-", "she-", "kha-", "re", "ra-", "tih", "pra-", "ti-", "ksha-", "nam", "ma-", "ma" },
                lineBEnd, 1, true);

            // 9. Dharadharendrana ndinivilasabandhubandhura
            AddLine(
                "Dharadharendrana ndinivilasabandhubandhura",
                new[] { "Dha-", "ra-", "dha-", "ren-", "dra-", "na", "ndi-", "ni-", "vi-", "la-", "sa-", "ban-", "dhu-", "ban-", "dhu-", "ra" },
                lineHigh);

            // 10. Sphuradigantasantati pramodamanamanase
            AddLine(
                "Sphuradigantasantati pramodamanamanase",
                new[] { "Sphu-", "ra-", "di-", "gan-", "ta-", "san-", "ta-", "ti", "pra-", "mo-", "da-", "ma-", "na-", "ma-", "na-", "se" },
                lineDesc);

            // 11. Krupakatakshadhorani nirudhadurdharapadi
            AddLine(
                "Krupakatakshadhorani nirudhadurdharapadi",
                new[] { "Kru-", "pa-", "ka-", "tak-", "sha-", "dho-", "ra-", "ni", "ni-", "ru-", "dha-", "dur-", "dha-", "ra-", "pa-", "di" },
                lineHigh);

            // 12. Kvachidigambare manovinodametuvastuni
            AddLine(
                "Kvachidigambare manovinodametuvastuni",
                new[] { "Kva-", "chi-", "di-", "gam-", "ba-", "re", "ma-", "no-", "vi-", "no-", "da-", "me-", "tu-", "vas-", "tu-", "ni" },
                lineB, 0, true);

            // 13. Jata bhujan gapingala sphuratphanamaniprabha  (.G'(K).R'..)
            AddLine(
                "Jata bhujan gapingala sphuratphanamaniprabha",
                new[] { "Ja-", "ta", "bhu-", "jan", "ga-", "pin-", "ga-", "la", "sphu-", "rat-", "pha-", "na-", "ma-", "ni-", "pra-", "bha" },
                lineHigh, 2);

            // 14. Kadambakunkuma dravapralipta digvadhumukhe
            AddLine(
                "Kadambakunkuma dravapralipta digvadhumukhe",
                new[] { "Ka-", "dam-", "ba-", "kun-", "ku-", "ma", "dra-", "va-", "pra-", "lip-", "ta", "dig-", "va-", "dhu-", "mu-", "khe" },
                lineDesc);

            // 15. Madandha sindhu rasphuratvagutariyamedure
            AddLine(
                "Madandha sindhu rasphuratvagutariyamedure",
                new[] { "Ma-", "dan-", "dha", "sin-", "dhu", "ra-", "sphu-", "rat-", "va-", "gu-", "ta-", "ri-", "ya-", "me-", "du-", "re" },
                lineHigh);

            // 16. Mano vinodamadbhutam bibhartu bhutabhartari
            AddLine(
                "Mano vinodamadbhutam bibhartu bhutabhartari",
                new[] { "Ma-", "no", "vi-", "no-", "da-", "mad-", "bhu-", "tam", "bi-", "bhar-", "tu", "bhu-", "ta-", "bhar-", "ta-", "ri" },
                lineB, 0, true);

            // 17. Om namah shivaay  (P..D(K).D(K)..P.m..P..) = 8.00 exact beats (2 bars of 4/4)
            const string omLine = "Om namah shivaay";
            Add(1.50f * B, P,  "Om",   omLine);
            Add(0.50f * B, DK, "na-",  omLine);
            Add(1.50f * B, DK, "mah",  omLine);
            Add(0.50f * B, P,  "shi-", omLine);
            Add(1.50f * B, m,  "vaa-", omLine);
            Add(2.50f * B, P,  "ay",   omLine, true);

            return list.ToArray();
        }

        private static GajBowController.SongNote[] BuildBellaCiaoNotes()
        {
            const float B = 60f / 120f; // 0.500s exact beat

            // Sargam aliases from user's chart (song SA = C4; lowercase = mandra/low octave)
            const float ga = E3;   // Ga  (low)
            const float dha = A3;  // Dha (low)
            const float ni = B3;   // Ni  (low)
            const float SA = C4;   // SA
            const float RE = D4;   // RE
            const float GA = E4;   // GA
            const float MA = F4;   // MA

            var list = new List<GajBowController.SongNote>(140);
            int dir = 1;

            string FingerForHz(float hz)
            {
                if (hz >= RE - 2f) return "Ring";
                if (hz >= ni - 2f) return "Middle";
                return "Index";
            }

            // Adds one lyric line; last note of every line rings the ghungroo (phrase end).
            // "~" marks a melisma note that continues the previous syllable.
            void AddLine(string verse, string[] syls, float[] notes, float[] beats)
            {
                int count = Mathf.Min(syls.Length, Mathf.Min(notes.Length, beats.Length));
                for (int i = 0; i < count; i++)
                {
                    float hz = notes[i];
                    list.Add(N(beats[i] * B, hz, syls[i], dir, FingerForHz(hz), i == count - 1, verse));
                    dir = -dir;
                }
            }

            // Ga Dha Ni SA Dha, Ga Dha Ni SA Dha  (8 beats = 2 bars)
            float[] notesOpen = { ga, dha, ni, SA, dha, ga, dha, ni, SA, dha };
            float[] beatsOpen = { 0.5f, 0.5f, 0.5f, 0.5f, 2f, 0.5f, 0.5f, 0.5f, 0.5f, 2f };

            // Ga Dha Ni SA, Ni Dha SA, Ni Dha, GA GA GA  (16 beats = 4 bars)
            float[] notesCiao = { ga, dha, ni, SA, ni, dha, SA, ni, dha, GA, GA, GA };
            float[] beatsCiao = { 0.5f, 0.5f, 0.5f, 2.5f, 0.5f, 0.5f, 3f, 0.5f, 0.5f, 1.5f, 1.5f, 4f };
            string[] sylsCiao = { "Oh", "bel-", "-la", "ciao", "bel-", "-la", "ciao", "bel-", "-la", "ciao", "ciao", "ciao" };
            const string ciaoLine = "Oh bella ciao, bella ciao, bella ciao, ciao, ciao";

            // RE GA MA MA, MA GA RE MA GA  (8 beats = 2 bars)
            float[] notesRise = { RE, GA, MA, MA, MA, GA, RE, MA, GA };
            float[] beatsRise = { 0.5f, 0.5f, 0.5f, 2.5f, 0.5f, 0.5f, 0.5f, 0.5f, 2f };

            // GA RE SA Ni GA, SA Ni SA Ni Dha  (12 beats = 3 bars)
            float[] notesFall = { GA, RE, SA, ni, GA, SA, ni, SA, ni, dha };
            float[] beatsFall = { 0.5f, 0.5f, 0.5f, 0.5f, 2f, 1f, 1f, 1f, 1f, 4f };

            void AddVerse(
                string openLine, string[] openSyls,
                string riseLine, string[] riseSyls,
                string fallLine, string[] fallSyls)
            {
                AddLine(openLine, openSyls, notesOpen, beatsOpen);
                AddLine(ciaoLine, sylsCiao, notesCiao, beatsCiao);
                AddLine(riseLine, riseSyls, notesRise, beatsRise);
                AddLine(fallLine, fallSyls, notesFall, beatsFall);
            }

            // Verse 1
            AddVerse(
                "Questa mattina, mi son svegliata",
                new[] { "Que-", "-sta", "mat-", "-ti-", "-na", "mi", "son", "sve-", "-glia-", "-ta" },
                "Questa mattina, mi son svegliata",
                new[] { "Que-", "-sta", "mat-", "-ti-na", "mi", "son", "sve-", "-glia-", "-ta" },
                "E ho trovato l'invasor",
                new[] { "E", "ho", "tro-", "-va-", "-to", "l'in-", "~", "-va-", "~", "-sor" });

            // Verse 2
            AddVerse(
                "Oh partigiano, portami via",
                new[] { "Oh", "par-", "-ti-", "-gia-", "-no", "por-", "-ta-", "-mi", "vi-", "-a" },
                "Oh partigiano, portami via",
                new[] { "Oh", "par-", "-ti-", "-giano", "por-", "-ta-", "-mi", "vi-", "-a" },
                "Che mi sento di morir",
                new[] { "Che", "mi", "sen-", "-to", "di", "mo-", "~", "~", "~", "-rir" });

            // Verse 3
            AddVerse(
                "E se muoio da partigiano",
                new[] { "E", "se", "muo-", "-io", "da", "par-", "-ti-", "-gia-", "~", "-no" },
                "E se muoio da partigiano",
                new[] { "E", "se", "muo-", "-io", "da", "par-", "-ti-", "-gia-", "-no" },
                "Tu mi devi seppellir",
                new[] { "Tu", "mi", "de-", "-vi", "sep-", "-pel-", "~", "~", "~", "-lir" });

            return list.ToArray();
        }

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
