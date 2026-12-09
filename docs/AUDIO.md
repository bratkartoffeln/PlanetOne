# Spielaudio

Die Effekte stammen aus zwei als CC0 veröffentlichten Bibliotheken von Kenney. PlanetOne liefert die ausgewählten Ogg-Vorbis-Dateien mit dem Spieler aus. Die Wiedergabe funktioniert offline.

| Quelle | Dateien im Spiel | Verwendung |
| --- | --- | --- |
| [Kenney · Interface Sounds](https://kenney.nl/assets/interface-sounds) | click_002, select_002, confirmation_002, error_003, maximize_006 | Menü, Auswahl, Auftragsbestätigung, Ablehnung, Bau- und Forschungsabschluss |
| [Kenney · Sci-fi Sounds](https://kenney.nl/assets/sci-fi-sounds) | impactMetal_002, engineCircular_003, spaceEngineSmall_002, thrusterFire_001 | Bauauftrag, Fahr- und Flugbefehle, Triebwerk |
| [Kenney · Sci-fi Sounds](https://kenney.nl/assets/sci-fi-sounds) | laserSmall_001, laserLarge_001, explosionCrunch_001, lowFrequency_explosion_000 | Leichtes Feuer, Raumwaffen, Geschütze, Explosionen |
| [yd · Background space track](https://opengameart.org/content/background-space-track) | MyVeryOwnDeadShip | Ruhige, rund 3:46 Minuten lange Weltraummusik in Schleife |

Die Musik ist ebenfalls als CC0 veröffentlicht. Kenney stellt die Effektpakete auch auf OpenGameArt bereit. [Interface Sounds](https://opengameart.org/content/interface-sounds) · [Sci-Fi Sounds](https://opengameart.org/content/sci-fi-sounds) · [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/)

Der Reiter **Audio** ist vom Titelbildschirm und aus einer Partie über **Einstellungen** erreichbar. Der Gesamtregler beeinflusst beide Kanäle. Stummschalten bewahrt die eingestellten Werte. Sichtbare Schüsse, Explosionen und Raketenstarts im Bildausschnitt werden entsprechend ihrer Position im Stereobild verteilt. Die Musik läuft bei Kamera- und Menüwechseln weiter.

Prüfaufrufe sind `tools/Unity.ps1 -Action Build`, `tools/Test-Presentation.ps1 -SessionUiOnly -Width 1024 -Height 720` und `tools/Test-Presentation.ps1 -CargoRocketOnly`. Der isolierte Spieler prüft Audioclips, Musikwiedergabe, den Auswahlton eines Frachters, Reglermischung, Speicherung und Menügröße. Im Test bleibt die physische Tonausgabe stumm.
