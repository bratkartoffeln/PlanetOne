# Spielaudio

PlanetOne kombiniert CC0-Aufnahmen mit eigenen synthetisierten Geräuschen. Alle Audiodateien liegen dem Spieler bei und funktionieren offline.

| Quelle | Dateien im Spiel | Verwendung |
| --- | --- | --- |
| [Kenney · Interface Sounds](https://kenney.nl/assets/interface-sounds) | click_002, select_002, confirmation_002, error_003, maximize_006 | Menü, Auswahl, Auftragsbestätigung, Ablehnung, Bau- und Forschungsabschluss |
| [Kenney · Sci-fi Sounds](https://kenney.nl/assets/sci-fi-sounds) | impactMetal_002, impactMetal_000, laserSmall_001, laserLarge_001, explosionCrunch_001 | Bauauftrag, metallischer Abschuss und Trefferklänge für leichte Waffen, Raumwaffen, Raketen und Geschütze |
| PlanetOne · Klangsynthese | TrackRoll, FlightConfirm, LaunchJet, FlightAir | Kurzes Kettenrollen, dezente Zielbestätigung für Schiffe, Raketenstart und leises Stereorauschen beim Kameraflug |
| PlanetOne · eigene Aufnahmen aus Klangsynthese | SoilImpact, HullBlast | Trockener Bodeneinschlag und kräftige Zerstörungsexplosion |
| [yd · Background space track](https://opengameart.org/content/background-space-track) | MyVeryOwnDeadShip | Ruhiger Ausklang bei einer Niederlage |

Die Aufnahme von yd und die Effektpakete von Kenney stehen unter CC0. Die zehn unten aufgeführten MP3-Aufnahmen wurden für PlanetOne bereitgestellt. [Interface Sounds](https://opengameart.org/content/interface-sounds) · [Sci-Fi Sounds](https://opengameart.org/content/sci-fi-sounds) · [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/)

## Soundtrack 1.0.67

Für die Zuordnung wurden alle sieben Dateien vollständig dekodiert und Lautstärkeverlauf, Frequenzverteilung und rhythmische Akzente verglichen. Die Laufzeiten sind gerundet.

| Titel im Spiel | Bereitgestellte MP3 | Dauer | Einsatz und musikalischer Verlauf |
| --- | --- | --- | --- |
| Aufbruch zu PlanetOne | PlanetOne Title Song.mp3 | 5:41 | Hauptmenü. Die gewünschte Titelaufnahme setzt leise ein und gewinnt über mehrere Minuten an Kraft. |
| Zwischen den Welten | PlanetOne Title Song(2).mp3 | 4:59 | Sonnensystem. Ein gleichmäßiger Puls und vergleichsweise geringe Lautstärkeschwankungen begleiten längere Flüge. |
| Stille Kartografie | PlanetOne Background Song 1.mp3 | 2:08 | Erkundung einer Oberfläche außerhalb der eigenen Kolonie. Das leiseste Stück der Auswahl hat wenig Höhen und besonders weiche Klangwechsel. |
| Lichter der Kolonie | PlanetOne Background Song 1(1).mp3 | 4:58 | Eigene Kolonie. Regelmäßige Akzente und ein allmählicher Aufbau begleiten Bau und Versorgung. |
| Feuerlinie | PlanetOne Background Song 3.mp3 | 3:27 | Bodengefecht. Deutliche Anschläge und ein bis zum Schluss wachsender Pegel tragen den Kampf. |
| Alarm im Orbit | PlanetOne Background Song 3(1).mp3 | 3:40 | Raumgefecht. Der besonders regelmäßige, bassbetonte Puls passt zu wiederholtem Beschuss. |
| Jenseits des Sprungtors | PlanetOne Title Song(1).mp3 | 6:29 | Missions- oder Spielsieg. Die längste Aufnahme baut sich von einem ruhigen Beginn zu einem ausgedehnten, kräftigen Finale auf. |

Ein beobachteter Schuss oder eine eigene Angriffswarnung löst eine zweisekündige Überblendung aus. Gefechtsstücke steigen bei Sekunde acht ein, wo ihr Puls bereits hörbar ist. Nach zwölf Sekunden ohne neue Kampfmeldung im laufenden Spiel kehrt die Musik zur aktuellen Ansicht zurück. Ruhige Titel setzen an der vorherigen Abspielstelle wieder ein. Stummschaltung und Musiklautstärke wirken auf beide Seiten der Überblendung.

Der Reiter **Audio** ist vom Titelbildschirm und aus einer Partie über **Einstellungen** erreichbar und zeigt den laufenden Musiktitel. Der Gesamtregler beeinflusst beide Kanäle. Stummschalten bewahrt die eingestellten Werte. Sichtbare Schüsse, Explosionen und Raketenstarts im Bildausschnitt werden entsprechend ihrer Position im Stereobild verteilt. Das Pausenmenü einer laufenden Partie behält deren Musik bei.

Panzer quittieren eine Fahrt mit 0,72 Sekunden Kettenrollen. Ein bestätigter Zielbefehl für Schiffe erklingt als kurzer, weich ausklingender Ton von 0,15 Sekunden. Auch bei einer Flotte haben zwei solche Bestätigungen mindestens 2,5 Sekunden Abstand. Beim Kameraflug blendet ein separater Windkanal mit der Kamerabewegung ein und aus. Er folgt der Effektlautstärke.

An der Mündung erklingt ein kurzer metallischer Abschuss. Am Ende des sichtbaren Geschossflugs folgt bei einem Treffer der lautere Klang der jeweiligen Waffenart. Auf freiem Gelände ist ein dumpfer Einschlag zu hören. Erst die bestätigte Zerstörung löst die stärkere Explosion aus. Eigene Stimmen für Einschläge und Explosionen halten sie auch bei mehreren gleichzeitig feuernden Einheiten hörbar.

Die Windows-Prüfungen laufen mit `tools/Test-Presentation.ps1` und den Schaltern `-SessionUiOnly -Width 1024 -Height 720`, `-CargoRocketOnly`, `-FlightOnly` und `-StrategicOnly`. Sie prüfen Menü, gespeicherte Lautstärken, reale Audioquellen im Gefecht und die leisen Flugübergänge. Im Test bleibt die physische Tonausgabe stumm.

## Musikauswahl und Waffenklänge ab 1.0.68

Unter **Einstellungen → Audio** ist **Situationsbedingte Hintergrundmusik** voreingestellt. Beim Ausschalten spielt der laufende Titel weiter. **Playlist öffnen** zeigt die Titel in Abspielreihenfolge. Ein Klick startet das gewählte Stück von vorn. In den letzten zwei Sekunden blendet der nächste Titel ein. Die Wahl des Musikmodus bleibt nach einem Neustart erhalten.

Der Laserimpuls der Korvette und die Raketen­zündung des Torpedoschiffs haben jeweils einen eigenen, für PlanetOne synthetisierten Klang. Sie verwenden den Effektkanal und dessen Lautstärkeregler.

## Drei weitere Musikstücke ab 1.0.73

| Titel | Originaldatei | Dauer | Einsatz und Klangverlauf |
| --- | --- | --- | --- |
| Transit im Sternenlicht | PlanetOne PF.mp3 | 5:54 | Raumflug. Ein regelmäßiger Puls, weiche Akzente und ein langsamer Lautstärkeanstieg tragen längere Reisen. Wechselt mit *Zwischen den Welten*. |
| Abfangkurs | PlanetOne PF(1).mp3 | 3:17 | Raumgefecht. Ein bassbetonter Rhythmus um 130 Schläge pro Minute treibt die Verfolgung an. Wechselt mit *Alarm im Orbit*. |
| Unter Sperrfeuer | PlanetOne PF(2).mp3 | 3:06 | Bodengefecht. Die markantesten Anschläge der drei Aufnahmen und mehr Energie in den Höhen begleiten das Gefecht. Wechselt mit *Feuerlinie*. |

Beim Eintritt in eine dieser Situationen wählt das Spiel zufällig einen der beiden Titel. Dauert die Situation länger als das Stück, blendet der andere Titel ein. Weitere Schüsse im laufenden Gefecht verlängern die Gefechtsmusik. In der manuellen Playlist folgen die drei Stücke in Tabellenreihenfolge auf *MyVeryOwnDeadShip*. Nach *Unter Sperrfeuer* beginnt die Liste wieder mit dem Titelsong *Aufbruch zu PlanetOne*.
