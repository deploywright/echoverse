# Echoverse — Creative Direction & Decision Register (Section 18)

**Series:** *Synthetic Worlds* — **S01E01:** *I Built a World That Listens*  
**Product Language:** English (voice recognition, commands, resident dialogue, TTS, UI, subtitles, documentation)  
**Art Direction:** Grounded preindustrial rural valley (~late 1700s to early 1800s reference; reversible)

---

## Decision Register

| Topic | Options | Working Reversible Default | Implications Before Final Lock |
|---|---|---|---|
| **Exact year vs. fictional calendar** | (A) Fixed real historical year (e.g., 1804) · (B) Fictional calendar/valley era | Fictional valley inspired by late 1700s–early 1800s | Avoids accidental anachronism disputes while keeping believable craft & trade. |
| **Regional culture** | (A) Central alpine village · (B) Neutral rural highland · (C) Custom fictional culture | Neutral rural highland valley (non-Western cliché) | Architectural variety and resident clothing remain modular in `CottageWorkshop` / `ValleyTailor`. |
| **Fantasy level** | (A) Strict realism + subtle sky shifts · (B) Echo as sole extraordinary element · (C) Light folklore | **(B)** Grounded realism; **Echo** is the distinctive extraordinary element | Keeps the world believable and visually striking on YouTube without breaking immersion. |
| **Protagonist look & abilities** | (A) Ordinary traveler who listens/influences via Echo · (B) Special avatar | **(A)** Grounded traveler; **no god-power avatar imagery** | Preserves documentary/experiment framing of *I Built a World That Listens*. |
| **Echo design & backstory** | (A) Woodland spirit companion · (B) Acoustic brass/glass lantern creature · (C) Silent observer | **(A)** Sculpted alpine woodland companion (`LittleListener`) with subtle brass collar bell & wool scarf | Original prototype preserved in Git history (`8e5c113`) for comparison footage. |
| **Can residents see Echo?** | (A) Visible within 14m · (B) Invisible to residents | **(A)** Visible within 14m (`ValleyPerception.cs`) | Allows emergent curiosity/reactions without forcing worship or omniscient knowledge. |
| **Can residents hear the creator?** | (A) Indirectly as valley sounds/atmospheric shifts · (B) Indirect shifts + direct face-to-face voice dialogue · (C) Never | **(B)** Indirect local audible cues (`heard_sounds`) for world/Echo commands AND direct face-to-face dialogue (`player_speak`, `[T]` focus lock, silent nearby `overheard` memory) | Preserves Echo-vs-NPC separation: clear world commands go to Echo while questions/remarks facing an NPC route directly to that resident. |
| **Voice routing & local LLM/TTS runtime** | (A) Ollama single-engine + SAPI TTS · (B) Scene-bound 6-slot CUDA `llama-server` + in-process CPU Piper ONNX TTS | **(B)** Hybrid Tier-1/Tier-2 voice routing (`AudioAIService` + `[T]` lock), scene-bound 6-slot CUDA `llama-server` (`127.0.0.1:8080`, `q8_0` KV, `-UseOllama` fallback), and CPU-only Piper ONNX TTS (`0 MB VRAM`) | Maximizes real NPC concurrency and removes `powershell.exe` TTS latency while freeing GPU VRAM on scene exit. |
| **Do residents know the world is artificial?** | (A) No (in-character) · (B) Discoverable in a later episode (e.g., S01E06) | **(A)** No automatic awareness | Leaves **EP06 (“Can AI Discover Its Own Creator?”)** open without spoiling EP01. |
| **Aging over time** | (A) Irreversible aging · (B) No aging yet | **(B)** No irreversible aging yet | Preserves recognizable cast continuity across long recordings & episodes. |
| **Cross-episode continuity** | (A) Single permanent world · (B) Persistent main slot + isolated experimental slots | **(B)** Persistent continuity with isolated `qa_*` / experimental save slots | Protects resident memories while enabling repeatable QA and YouTube tests. |
| **Provocative social scenarios** | (A) Always enabled · (B) Configurable | **(B)** Configurable (`fight` gated by hostility/trust; experimental scenarios opt-in) | Prevents scripted chaos and keeps emergent moments authentic. |

---

## Restart Record (Quick Reference)

- **Active branch:** `master-backlog-overhaul-v2` (Unity voice router integration prepared on `voice-router-unity-integration`; origin: `https://github.com/deploywright/echoverse.git`)
- **Primary checkout:** `D:\app\deploywright\echoverse\echoverse`
- **Review checkout (read-only reference):** `D:\app\deploywright\EchoverseReview_81cd337` (`70bb901`)
- **Canonical scene:** `Assets/Echoverse/Scenes/ProfessionalWorld/Echoverse_ProfessionalWorld.unity`
- **Unity version:** `6000.3.29f1` (URP)
- **Local services:** `Start-Echoverse.ps1` (scene-bound 6-slot CUDA `llama-server` `8080` with `-UseOllama` fallback on `11434`, AudioAI `8765`, NPCAI `8766`, in-process CPU-only Piper ONNX TTS `0 MB VRAM`); stop cleanly with `Stop-Echoverse.ps1`
- **Saves directory:** `%LOCALAPPDATA%\Echoverse\Saves`
- **Footage archive:** `DevelopmentFootage/` (`DF-001`..`DF-976`, `missing=0`, `mdSynced=True`); external backups in `D:\app\deploywright\echoverse_DevelopmentFootage_Backups\`
