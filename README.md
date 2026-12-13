# Hunter Thief: Shadow Infiltration

Game **2D Top-Down Grid Stealth Action & Strategy** yang dikembangkan menggunakan **Unity 6 (6000.3.12f1 LTS, URP 2D)** dengan alur kerja **Generative AI-Assisted Game Development**.

## Deskripsi Singkat
Pemain berperan sebagai seorang penyusup (*Thief*) yang menyelinap masuk ke benteng dungeon untuk mencuri seluruh **Diamond** kristal biru tanpa tertangkap sorotan senter penjaga (*Hunter Guard*).

## Fitur Utama
- **Taktis 3 Kotak Grid:** Pergerakan berbasis grid (maksimal 3 petak per klik) dengan *highlight* jangkauan hijau/merah.
- **AI Senter Radar Raycast 2D:** Penjaga berpatroli mengikuti rute *waypoint*; sorotan senter terhalang dinding dan box sehingga pemain dapat bersembunyi secara aman. Status AI dinamis: *Patrol → Surprised → Attacking (Burst 3 Peluru) → Chasing → Alert Return*.
- **Stealth Dash Kill:** Klik musuh dari belakang/luar radar dalam jarak 2 blok untuk melancarkan *dash* instan dan melumpuhkan musuh tanpa terluka.
- **Multi-Level & UI Lengkap:** Main Menu, Setting Panel (slider Music/SFX & Mute terpisah), Quit Confirmation, Win/Lose Panels, 2 level gameplay (`In_Game_lvl_1` & `In_Game_lvl_2`), serta BGM & 11 SFX.

## Struktur Proyek
- `Assets/Scenes/` — `MainMenuScene.unity`, `In_Game_lvl_1.unity`, `In_Game_lvl_2.unity`
- `Assets/Script/` — `PlayerMovement.cs`, `PlayerCombat.cs`, `EnemyController.cs`, `EnemyCombat.cs`, `Bullet.cs`, `DiamondGoal.cs`, `CameraFollow.cs`, `GameManager.cs`, `MainMenuManager.cs`, `AudioManager.cs`
- `Assets/Editor/` — `UIAndMenuBuilder.cs`, `HunterThiefSceneSetup.cs`
- `Assets/Asset/` — Aset UI, font, dan sprite game
- `Assets/Audio/` — BGM Main Menu, BGM In-Game, dan 11 SFX (`.wav`)
- `Assets/Prefabs/` — Prefab peluru dan objek gameplay

## Pengembang
- **Nama:** Muhammad Yusuf Putra
- **NRP / Kelas:** 5224600030 / 3 D4 Game Technology A
- **Institusi:** Politeknik Elektronika Negeri Surabaya (PENS)
