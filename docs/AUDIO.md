# Spielaudio

PlanetOne kombiniert CC0-Aufnahmen mit eigenen synthetisierten Geräuschen. Alle Audiodateien liegen dem Spieler bei und funktionieren offline.

| Quelle | Dateien im Spiel | Verwendung |
| --- | --- | --- |
| [Kenney · Interface Sounds](https://kenney.nl/assets/interface-sounds) | click_002, select_002, confirmation_002, error_003, maximize_006 | Menü, Auswahl, Auftragsbestätigung, Ablehnung, Bau- und Forschungsabschluss |
| [Kenney · Sci-fi Sounds](https://kenney.nl/assets/sci-fi-sounds) | impactMetal_002, impactMetal_000, laserSmall_001, laserLarge_001, explosionCrunch_001 | Bauauftrag, metallischer Abschuss und Trefferklänge für leichte Waffen, Raumwaffen, Raketen und Geschütze |
| PlanetOne · Klangsynthese | TrackRoll, FlightConfirm, LaunchJet, FlightAir | Kurzes Kettenrollen, dezente Zielbestätigung für Schiffe, Raketenstart und leises Stereorauschen beim Kameraflug |
| PlanetOne · eigene Aufnahmen aus Klangsynthese | SoilImpact, HullBlast | Trockener Bodeneinschlag und kräftige Zerstörungsexplosion |
| [yd · Background space track](https://opengameart.org/content/background-space-track) | MyVeryOwnDeadShip | Ruhige, rund 3:46 Minuten lange Weltraummusik in Schleife |

Die Musik ist ebenfalls als CC0 veröffentlicht. Kenney stellt die Effektpakete auch auf OpenGameArt bereit. [Interface Sounds](https://opengameart.org/content/interface-sounds) · [Sci-Fi Sounds](https://opengameart.org/content/sci-fi-sounds) · [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/)

Der Reiter **Audio** ist vom Titelbildschirm und aus einer Partie über **Einstellungen** erreichbar. Der Gesamtregler beeinflusst beide Kanäle. Stummschalten bewahrt die eingestellten Werte. Sichtbare Schüsse, Explosionen und Raketenstarts im Bildausschnitt werden entsprechend ihrer Position im Stereobild verteilt. Die Musik läuft bei Kamera- und Menüwechseln weiter.

Panzer quittieren eine Fahrt mit 0,72 Sekunden Kettenrollen. Ein bestätigter Zielbefehl für Schiffe erklingt als kurzer, weich ausklingender Ton von 0,15 Sekunden. Auch bei einer Flotte haben zwei solche Bestätigungen mindestens 2,5 Sekunden Abstand. Beim Kameraflug blendet ein separater Windkanal mit der Kamerabewegung ein und aus. Er folgt der Effektlautstärke.

An der Mündung erklingt ein kurzer metallischer Abschuss. Am Ende des sichtbaren Geschossflugs folgt bei einem Treffer der lautere Klang der jeweiligen Waffenart. Auf freiem Gelände ist ein dumpfer Einschlag zu hören. Erst die bestätigte Zerstörung löst die stärkere Explosion aus. Eigene Stimmen für Einschläge und Explosionen halten sie auch bei mehreren gleichzeitig feuernden Einheiten hörbar.

Die Windows-Prüfungen laufen mit `tools/Test-Presentation.ps1` und den Schaltern `-SessionUiOnly -Width 1024 -Height 720`, `-CargoRocketOnly`, `-FlightOnly` und `-StrategicOnly`. Sie prüfen Menü, gespeicherte Lautstärken, reale Audioquellen im Gefecht und die leisen Flugübergänge. Im Test bleibt die physische Tonausgabe stumm.
