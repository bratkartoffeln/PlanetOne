# M15 · Balance und Plattformabnahme

Version 1.0.45, Windows x64, Unity 6000.3.29f1. P28 umfasst die Kampagne, beide Sprungtor-Siegbedingungen und den Installationsweg auf Windows. Für weitere Plattformen hält dieser Nachweis die Voraussetzungen und die noch ausstehenden Geräteprüfungen fest.

## Referenzpartien und Bedienung

Die Kampagne beginnt mit „Erste Ernte“. Der Test baut die Farm, speichert während des Baus, lädt den Platz und erreicht das Nahrungsziel. In „Konvoi nach Vesper“ bringt ein Frachter zwölf Kristalle zum Ziel. Ein älterer Spielstand behält die Freischaltung. Das separat startbare Bergungsszenario prüft Zeitablauf und Neustart.

F05 beginnt mit Seed 8026, zwei eigenständig wirtschaftenden Gegnern und gleichen Startbeständen. In der militärischen Variante folgen auf den Verlust des Frachters Ersatzbau, Wiederaufnahme der Versorgung und die Sicherung des Sprungtors. In der kooperativen Variante liefern die Partner acht Metall und zwei Bauteile als Gegenleistung. Der tatsächliche Handel, der Industriebestand und die Empfänger des Sieges sind Teil der Kernprüfung. Die Referenz beschreibt einen erreichbaren Spielverlauf für diesen Seed. Ein Vergleich der Spielstärken menschlicher Spieler erfordert eigene Partien.

In der Sonnensystemansicht laufen anonyme gestrichelte Bahnen über dieselben Keplerellipsen wie die später entdeckten Planeten. Ein Einzelbild mit und ohne die äußerste unentdeckte Bahn vergleicht die gerenderten Pixel. Die Sichtprüfung kontrolliert die Auswahl und das Modell jedes unbekannten Körpers. Ein besiedelter, zuvor erkundeter Mond zeigt zum Schluss sein Modell und die durchgezogene Mondbahn. [TEST-060](ACCEPTANCE_TESTS.md#test-060--kartierte-umlaufbahnen-und-m15-abnahme)

## Ergebnisse auf dem Windows-Zielgerät

Die 265 Kernprüfungen bestanden. Im gebauten Windows-Spiel erreichte das Koloniekonsortium den Alleinsieg nach 49.791 Takten. Aster produzierte dafür unter anderem 1.115 Metall und 231 Bauteile. Die Koalition mit dem Helios-Verbund gewann nach 33.600 Takten. Beim Standardtempo von 0,5× entsprechen die beiden Strategien rund 83 bzw. 56 Minuten ohne Menüpausen. Beide Siegstände ließen sich erneut laden. Das Sprungtormenü zeigt jetzt die siegreichen Fraktionen direkt unter der Überschrift und führt darunter den abgeschlossenen Sicherungsauftrag auf. Im separaten .NET-Kernlauf endete die militärische Variante bei Takt 49.267 und die kooperative ebenfalls bei Takt 33.600. Der Referenzspieler reagiert auf tatsächliche Ankünfte, Ressourcen und Verluste der jeweiligen Laufzeit.

Auf der Kopie des geprüften Spielstands waren Pelagias und Zephyrs Bahnen sichtbar. Zephyrs äußere Ellipse veränderte im gerenderten Vergleich 3.825 Bildpunkte oberhalb der Prüfschwelle. Beide Körper blieben verborgen und unauswählbar. Der SHA-256-Vergleich des ursprünglichen Slots vor und nach der Prüfung war identisch.

Gemessen auf Windows 11 mit Core i7-13700, GeForce RTX 3060 Ti und Direct3D 11. Die Messstände umfassen je fünf Welten und zwei KI-Fraktionen.

| Endstand und Auflösung | Takt p95 beim Start / im Endstand | Bildintervall p95 System / Oberfläche | Arbeitssatz | Gebäude / Schiffe / laufende Kuriere |
| --- | --- | --- | --- | --- |
| Koalitionssieg, 1280 × 720 | 0,67 / 2,18 ms | 16,65 / 16,69 ms | 393 MiB | 78 / 9 / 8 |
| Alleinsieg, 1440 × 900 | 0,54 / 2,74 ms | 16,67 / 16,76 ms | 289 MiB | 100 / 17 / 7 |

Beide Profile erfüllten die p95- und Speicherbudgets. Einzelne CPU-Takte dauerten im ausgebauten Endstand 56,92 bzw. 66,28 ms. Die aktiven KI-Takte über einer Millisekunde erreichten dort 50,24 bzw. 59,47 ms im 95. Perzentil. Die Prüfung umfasst Eingabe über die Spieladapter, alle drei Layouts und gerenderte Bilder auf einem isolierten Desktop. Eine manuelle Spielrunde mit physischer Maus und Tastatur steht aus.

## Reproduktion unter Windows

Im Projektstamm in PowerShell ausführen. Die Spieltests laufen auf einem separaten Windows-Desktop und verwenden eigene Speicherplätze unter `TestResults/Presentation`. Der optionale Spielstand bei `-BalanceOnly` wird als Kopie für die Sichtprüfung geladen.

```powershell
.\tools\Test-Core.ps1
.\tools\Unity.ps1 -Action Build
.\tools\Test-Presentation.ps1 -BalanceOnly
.\tools\Test-Presentation.ps1 -PerformanceOnly -ReferenceSave TestResults/Reference/cooperative-victory.json -Width 1280 -Height 720
.\tools\Package-Windows.ps1 -CompilerPath TestResults/Toolchains/InnoSetup-6.4.3/ISCC.exe
.\tools\Test-Installer.ps1 -RunPlayer -ReferenceSave TestResults/Reference/victory.json
```

Die Referenzmessung erfasst je 5.000 Simulationstakte zu Partiebeginn und im ausgebauten Endstand. Für die System- und die Kolonieansicht folgen nach 60 Aufwärmbildern jeweils 360 Bilder bei pausierter Simulation. Die Grenzwerte aus T-052 betragen 20 ms pro Simulationstakt und 33,3 ms pro Bild für das 95. Perzentil sowie 2 GiB Arbeitsspeicher. [Messverfahren](M8_NACHWEIS.md)

## Weitere Zielplattformen

Auf dem verwendeten Editor ist das Windows-Standalone-Modul installiert. Die folgende Einschätzung leitet den Portierungsaufwand aus dem Projekt und den Werkzeugen der Anbieter ab. Für diese Ziele stehen Geräteabnahmen aus.

| Ziel | Machbarkeit für PlanetOne | Erster Abnahmelauf auf dem Zielgerät |
| --- | --- | --- |
| Desktop-Browser | Unity-Web-Export und WebGL-Shader prüfen. Der Speicheradapter verwendet `File.Replace` mit Sicherung. Ein Browser-Port braucht einen nachweislich dauerhaften, unterbrechbaren Speicherablauf. [Unity Web](https://docs.unity3d.com/6000.3/Documentation/Manual/webgl-technical-overview.html) | In aktuellen Desktop-Browsern die Kampagne speichern, den Tab schließen und die Partie erneut laden. Mausrad, Rechtsklick, Browser-Kontextmenü, Tabulator und Vollbild sowie Speicherbedarf der Kugeloberfläche testen. |
| Android | Unity-Android-Modul mit SDK, NDK und JDK. Mehrfachauswahl, Kamera und Befehlsmenü brauchen Touch-Gesten, sichtbare Kosten einen Ersatz für Mouseover. [Android-Werkzeuge](https://docs.unity3d.com/6000.3/Documentation/Manual/android-sdksetup.html) | Auf Telefon und Tablet zoomen, mehrere Einheiten auswählen und präzise bauen. Nach App-Wechsel und Prozessneustart laden. Bildzeit, Temperatur und Lesbarkeit im längeren Spiel messen. |
| iOS und iPadOS | Unity exportiert ein Xcode-Projekt. Der lokale Gerätebuild erfordert einen Mac mit Xcode und Gerätesignierung. Gemeinsame Touch-Bedienung sowie sichere Bildschirmränder berücksichtigen. [iOS-Build](https://docs.unity3d.com/6000.3/Documentation/Manual/iphone-BuildProcess.html) | Auf iPhone und iPad eine Mission bedienen, nach Sperren und Entsperren fortsetzen und nach vollständigem Neustart laden. Metal-Darstellung von Gelände, Nebel, gestrichelten Bahnen und Bedienelementen prüfen. |
| PlayStation | Zugang zu Plattformwerkzeugen und Entwicklungshardware erforderlich. Controller-Fokus für Katalog, Systemkarte und Bauplatzwahl sowie profilspezifisches Speichern vorsehen. [Unity für PlayStation](https://unity.com/solutions/playstation) | Eine Kampagnenmission vollständig mit Controller bedienen. Profilwechsel, Ruhezustand, Wiederaufnahme, Speicherkonflikt und Lesbarkeit am Fernseher prüfen. |
| Xbox | Nach Zugang zum Konsolenprogramm Eingabe, Nutzerzuordnung und Spielstandanbindung auf Zielhardware integrieren. [Unity für Xbox](https://unity.com/solutions/xbox) | Controller ab- und anmelden, Benutzer wechseln und die Partie nach Suspend fortsetzen. Gruppenbefehle und beide Kameras ohne Maus bedienen. |
| Nintendo Switch | Plattformzugang und Hardware erforderlich. Für Handheld und Dock unterschiedliche Bildschirmgrößen sowie GPU- und Speicherbudgets einplanen. [Unity für Nintendo Switch](https://unity.com/solutions/nintendo-switch) | Im Handheld eine Einheit ausbilden, während der Partie ins Dock wechseln und mit Controller weiterbauen. Auflösung, Lesbarkeit, Suspend und Speichern auf dem Gerät prüfen. |
| macOS und Linux | Zusätzliche Standalone-Builds, passende Auslieferung und ein portabler Ersatz für die Windows-Arbeitssatzmessung erforderlich. | Auf Mac mit Metal bzw. Linux mit passendem Grafiktreiber starten. Maus und Trackpad, Shader, Dateisicherung und Wiederherstellung sowie eine vollständige Mission auf jeder Plattform prüfen. |

Eine Portierung beginnt mit der Auswahl von Plattform, Eingabegeräten und Referenzhardware gemäß D-058.
