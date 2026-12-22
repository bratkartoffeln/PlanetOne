# Abnahmeszenarien für PlanetOne

## TEST-037 Direkte Rechtsklickbefehle und sichtbare Ziele

- **Grundlage:** GUI-012/019, ARCH-002/003/015, D-042, T-066, P06/P08/P20.
- **Ablauf:** In ausdrücklicher Militär-/Invasionsprüfkarte vorhandenen Tank und bewaffnetes Schiff auswählen. Rechtsklick auf freien Boden/Raum sowie sichtbaren Kriegsgegner ausführen; Auswahlrahmen und Cursor im echten Render prüfen. Danach Strg + Rechtsklick, Diplomatieaktion, Rechtsziehen, neutralen und verdeckten Gegner prüfen. Keine globalen Mausereignisse einspeisen.
- **Erwartung:** Ein kurzer Rechtsklick reiht genau einen passenden Auftrag je ausgewähltem geeignetem Akteur ein, der im Core akzeptiert wird. Strg-Rechtsklick öffnet nur das Menü, Ziehen erteilt nichts. Auswahlrahmen umfasst das echte Modell; rotes Fadenkreuz erscheint nur am zulässigen sichtbaren Angriffsziel. Neutralität und verdeckte Ziele lösen weder Angriff noch Krieg aus. Menü/Diplomatie erzeugt keine impliziten Befehle.
- **Stand:** Aktuelle Core- und gezielte 720p-Playernachweise bestanden. Zahlen, Bildherkunft und abschließender Gesamtlauf stehen im [GUI-/Verkehrsnachweis](GUI_BEWEGUNG_BAU_NACHWEIS.md).

## TEST-038 Physischer Verkehr und kooperatives Platzmachen

- **Grundlage:** SURFACE-010, SPACE-012, LOG-014, ARCH-001/003/014/017, D-043, T-067/069, P05/P06/P08/P19.
- **Ablauf:** Gegenverkehr, Kreuzungen, gemeinsame Ankunftsziele, eigene Einschließung mit einer freien Ausweichfläche und eine wirklich geschlossene fremde Blockade prüfen. Mehrgliedrige Boden-Ausweichkette, Kurier-/Baufahrzeugverkehr, blockierte Rekrutierungs-/Entlade-/Schiffsstartplätze und später belegten Raum-Ankunftsslot ergänzen. Reale Hafenfracht abwickeln, während des Ausweichens speichern/laden und denselben Ablauf fortsetzen. Straßenunterbrechung in einer Kurve muss die tatsächliche Position erhalten.
- **Erwartung:** Körper und vollständige Tickstrecken bleiben getrennt; keine Teleportation, keine fremden Platzmachbefehle und kein vorgetäuschter Abschluss. Lösbare eigene Blockaden öffnen eine Lücke, begrenzte unlösbare Räume dürfen warten. Ursprüngliche Aufträge, Besatzung, Ladung, Reservierungen und bereits bezahlte Produktion bleiben erhalten. Ein freier Ausgang setzt genau den vorhandenen Auftrag fort. Spieler und KI verwenden dieselbe Dockregel und erlaubte Sicht. Schema 13 setzt Warte-/Ausweichzustände identisch fort.
- **Stand:** Aktuelle Core- und gezielte 720p-Playernachweise bestanden. Zahlen, Bildherkunft und abschließender Gesamtlauf stehen im [GUI-/Verkehrsnachweis](GUI_BEWEGUNG_BAU_NACHWEIS.md).

## TEST-039 Planetenfokus und nahtfreie Kugeltexturen

- **Grundlage:** GUI-020/021, SPACE-006/009, ARCH-002/004, D-044, T-068, P20.
- **Ablauf:** Seitenlistenwahl aus System und Oberfläche ausführen, Zwischenpositionen und Zielansicht prüfen. Einen Planeten zentrieren und seine fortlaufende Keplerbewegung beobachten; mit Pan, Rotation, Zoom und Pos1 lösen. Jeden Planetentyp mit dem Texturmeridian frontal rendern, angrenzende Pixel und erhaltenen Oberflächenkontrast vergleichen.
- **Erwartung:** Sanfte Systemfahrt statt Sprung; danach bleibt der bewegte Planet im Viewportzentrum. Oberflächenauswahl führt erst animiert ins System, ohne die andere Oberfläche automatisch zu öffnen. Manuelle Kameraaktion beendet die Verfolgung. Keine Änderung an Simulation, Umlaufparametern oder Pausenzustand. Rotation zeigt keine harte Meridian-/Mip-Kante und erhält sichtbare Texturdetails.
- **Stand:** Aktuelle Core- und gezielte 720p-Playernachweise bestanden. Zahlen, Bildherkunft und abschließender Gesamtlauf stehen im [GUI-/Verkehrsnachweis](GUI_BEWEGUNG_BAU_NACHWEIS.md).

## TEST-034 Lesbare Menüs, Modelle und Ansichtsübergang

- **Grundlage:** P20/P22, GUI-001 bis GUI-007, GUI-015/018, D-038/039, T-059/061/062.
- **Ablauf:** Alle drei Layouts in System und Oberfläche bei 1440×900 sowie 1280×720 prüfen. Schrift unabhängig von der UI-Größe auf 90, 100 und 140 Prozent setzen, speichern und erneut laden. Start-, Pause-, Speichern/Laden-, Bau-, Militär-, Flotten-, Forschungs-, Logistik- und Diplomatieansichten öffnen; lange Listen und Bestätigungen bedienen. Gültige/ungültige Gebäudemodelle als Vorschau, Bauphasen und natürliche Oberflächen mehrerer Welttypen prüfen. System-/Oberflächenfahrt in beide Richtungen ausführen, auch bei bereits pausierter Partie.
- **Erwartung:** Funktionen bleiben erreichbar, Beschriftungen und Auswahlzustände lesbar, Inhalt über Scrollbereiche zugänglich. Navigation erzeugt keine Spielbefehle, keine Eingabe fällt durch einen Dialog. Schriftwechsel verändert keine Spielregeln. Neue reguläre Karten haben 40 × 32 Waben und unregelmäßige, vom Seed bestimmte Waldflächen. Vorschau und tatsächliches Modell entsprechen sich; Bauphasen folgen den realen Daten. Die Kamerafahrt umfasst 1,8 Sekunden Animation zuzüglich variabler Oberflächenvorbereitung bei sichtbarem Planeten. Der auf Frames verteilte Aufbau wird mit Gesamtdauer und längstem einzelnen Aufbauabschnitt gemessen. Die Fahrt verändert weder Schiffspositionen noch Waren oder den Pausenzustand; die Systemrückfahrt erhält den vorherigen Ausschnitt.
- **Prüfstand 1.0.18:** Windows-Build und vollständiger 1440×900-Lauf `20261125-204115` mit 849 Einzelbedingungen bestanden. Nach der Sitzungs-Weltauswahlkorrektur besteht `20261125-210425` mit 75 Bedingungen; nach abschließender Rahmenkorrektur besteht die 1280×720-Prüfung `20261125-211108` mit 302 Bedingungen. Der vollständige Lauf wurde nach diesen letzten Korrekturen nicht erneut ausgeführt. Der spätere Aufbau erreicht 22,626 ms maximal je Abschnitt und 252,300 ms gesamte Vorbereitungszeit unter der Blende. [Bilder, Laufreihenfolge und Messprofil](GUI_BEWEGUNG_BAU_NACHWEIS.md#prüfstand).

## TEST-035 Physischer Bau mit gemeinsamem Fahrzeugpool

- **Grundlage:** P04/P05/P19, SURFACE-005/006/007, ECO-002, LOG-004/008, ARCH-001/014, D-040, T-063/064.
- **Ablauf:** Regulär bezahlen und Material liefern lassen; danach Anfahrt, Arbeit und Rückkehr verfolgen. Alle vier Kuriere zunächst belegen; mehrere gelieferte Baustellen unterschiedlicher Priorität freigeben. Straße während Anfahrt, vor Ort und auf Rückfahrt unterbrechen und wiederherstellen. Vor Ankunft und nach Arbeitsbeginn abbrechen, Baustelle militärisch zerstören und Besitz wechseln. In unterbrochener Anfahrt und Rückgewinnung speichern/laden und exakt fortsetzen. Manipulierte Fahrzeugladung und doppelte Baustellenbesetzung ablehnen.
- **Erwartung:** Ohne freies, tatsächlich angekommenes Fahrzeug kein Fortschritt; maximal zwei Baueinsätze einschließlich Rückkehr aus vier Kurierkapazitäten. Material wird einmalig vor Ort verbraucht. Bauzeit folgt der verdoppelten Definition und Produktivität. Warten erhält Position und Kapazität, ein Abbruch teleportiert weder Fahrzeug noch Rückfracht. Unbegonnener Bau erhält Material vollständig; nach Beginn gilt die bestehende 50-Prozent-Rückgewinnung, militärische Zerstörung erstattet Baukosten nicht. IDs, Warenbilanzen und gespeicherte Fortsetzung stimmen.
- **Prüfstand 1.0.18:** Neun dedizierte Core-Tests und bestehende Logistik-/Integritätsprüfungen bestanden. Fahrzeug-/Bauphasen sind in den isolierten Darstellungsprüfungen und den ausgewählten [Bauaufnahmen](GUI_BEWEGUNG_BAU_NACHWEIS.md#ausgewählte-renderbilder) dokumentiert; die zeitliche Gültigkeit der vollständigen und späteren gezielten Läufe ist dort getrennt ausgewiesen.

## TEST-036 Geglättete Fahrt und ehrliche Kampfvisualisierung

- Einen gedreht gebauten Geschützturm auf ein seitliches Ziel ausrichten lassen. Während des Schwenks bleibt die Munition im Magazin. Beim Abschuss muss das sichtbare Rohr auf das Ziel zeigen.
- **Grundlage:** P06/P07/P08/P11/P20, GUI-005/010/016/017, SPACE-001/005, ARCH-001/002/004, T-060.
- **Ablauf:** Kurier, Baufahrzeug, Bodenverband und Schiff bei 0,25×, 0,5×, 1× und 2× sowie Pause bewegen; Rechts-/Linkskurven, Gebäudeeinfahrten, Stillstand, Kameradrehung und Ansichtswechsel vergleichen. Fahrbahn und Kurierweg überlagern. Raumansicht zoomen und Bahnlinienbreite messen, größere Asteroiden wählen. Einen echten Boden-/Raumschuss und eine Zerstörung auslösen; danach dieselben Fälle ohne Sicht sowie ohne Munition prüfen. Turm bei abweichender Fahrzeugrichtung beobachten. Kampf speichern/laden.
- **Erwartung:** Zwischenbilder sind geglättet, Simulationsweg und Zeit bleiben autoritativ; Kurierdarstellung folgt der gezeichneten Straße. Türme richten sich unabhängig aus. Orbitlinien bleiben nominal 1,25 Bildschirm-Pixel breit. Sichtbare Effekte entstehen aus tatsächlich ausgegebenen Kampfereignissen, verursachen keinen zusätzlichen Schaden und verraten keine verdeckten Ziele. Der begrenzte Ereignisstrom wird nicht gespeichert oder nach Laden wieder abgespielt.
- **Prüfstand 1.0.18:** Drei Core-Tests für echte Ausgaben, Sichtgrenzen und den begrenzten transienten Strom bestanden. Render-/Bewegungsprüfungen sind Teil der dokumentierten vollständigen und gezielten Player-Läufe. Diese prüfen die bisherige Bewegungsdarstellung; die anschließend beauftragte Kollisions-/Platzmachlogik benötigt eigene Nachweise. [Läufe und Bilder](GUI_BEWEGUNG_BAU_NACHWEIS.md#prüfstand).

## TEST-033 Startmenü und getrennte Spielstände

- **Grundlage:** M9/P22, GUI-013/014, ARCH-014/015, D-037, T-057/058.
- **Ablauf:** Startmenü ohne laufende Partie prüfen; alle drei regulären Szenarien mit festem Seed starten und den vollständigen Zustand mit der jeweiligen Szenariofabrik vergleichen. Ungültigen Seed, abgebrochenen Partiewechsel und Navigation durch die Starthilfe prüfen. Verschiedene Partien in getrennten Plätzen speichern; belegtes Ziel zunächst abbrechen, anschließend bestätigen. Hauptdatei beschädigen, ausdrücklich Sicherung laden, erneut speichern. Eine unterstützte Einzeldatei laden und in einen neuen Platz speichern; nicht unterstützte Formate verständlich ablehnen, ohne die Datei zu verändern. Alle Plätze füllen. Zwischen regulärer Partie und Prüfkarte zurückwechseln.
- **Erwartung:** Exakte Zustände und Sicherungen, keine zusätzlichen Bestände, keine Änderung anderer Plätze oder alter Dateien. Fehler und Abbruch erhalten Simulation und Speicherziel. Volle Plätze bewirken keinen automatischen Ersatz. F9 bestätigt vor dem Laden. Menüs sperren Welteingaben; Spielzeit steht still, ein zuvor pausiertes Spiel bleibt nach dem Schließen pausiert. Start- und Speicheransichten bleiben in allen drei Layouts bei 1440×900 und 1280×720 erreichbar.
- **Prüfarten:** Dateiverhalten in unabhängigen Core-/Plattformtests; Controllerpfade und gerenderte GUI im isolierten Windows-Player. Physische Bedienung und subjektive Verständlichkeit sind keine automatisch bestandenen Kriterien. [Nachweis](M9_NACHWEIS.md).

## TEST-032 Objektbefehle und Kontextmenüs

- **Grundlage:** GUI-012, D-036, T-055/056, P20.
- **Ablauf:** In allen drei Layouts ein eigenes Gebäude/eine Einheit wählen, Menü am unteren Bildschirmrand öffnen, Priorität/Betrieb über die tatsächlichen Befehle ändern. Seit GUI-019 mit gewähltem Schiff eine Welt per **Strg + Rechtsklick** anklicken und ausdrücklich den Flug auslösen. Menüs per Escape/Außenklick schließen; während eines offenen Menüs Besitz wechseln, Ansicht wechseln und einen modalen Dialog öffnen. Mit ausgewählter Truppe am Gelände rechts ziehen.
- **Erwartung:** Öffnen/Navigieren verändert keine Simulation. Erst die konkrete Aktion übergibt genau den gewünschten Actor-/Target-/Planet-Bezug. Besitz-/Sicht-/Existenzänderung verhindert veraltete Aktionen. Kein Durchklicken, kein Kamera-/Einheitenbefehl durch Menübedienung, kein Befehl durch Ziehen. Rückbau benötigt Bestätigung und erreicht danach den echten Gebäudelifecycle. Menü bleibt bei 1280×720, 1440×900 und großer Skalierung erreichbar. Spezialbefehle sind an die passenden Einheitentypen gebunden.
- **Nachweis:** Isolierter Windows-Player, echte GUI-Bilder und gemeinsame Eingabeadapter; keine physische manuelle Bedienung behaupten. [Ergebnisse](BEFEHLS_GUI_NACHWEIS.md).

## TEST-031 M8 – echte Dateien, erreichbares Material und vollständiger Export

- **Grundlage:** P19–P21, TEST-020 bis TEST-022, ARCH-014 bis ARCH-016, D-035 und T-052 bis T-054.
- F05 beginnt mit drei gleichen endlichen Kolonien und zwei unbesiedelten Kristallmonden. Regulärer Aufbau, automatische physische Fracht, Forschung, bezahlte KI-Invasion, vorbereitete Verteidigung, echter Konvoiverlust, bezahlter Wiederaufbau und abgeschlossenes Torziel sind in einem durchgehenden Zustand nachzuweisen. Keine Testressourcen oder vorbereiteten Gratisflotten.
- Zweiter Verlauf: real erfüllte beidseitige Handelslieferung und gemeinsamer Koalitionssieg. Nichtteilnehmer gewinnen nicht. Globale Industriewarenbilanzen und Kennungen bleiben erhalten.
- Echte Dateisnapshots während Frachtbeladung/Flug, Truppenabstieg, Besetzung, Kündigungsfrist und Toraktivierung vergleichen, einschließlich exakter Fortsetzung. Defekte/übergroße/gesperrte Dateien dürfen weder den laufenden Zustand noch die letzte gültige Sicherung zerstören.
- Eine im geladenen Stand unbekannte zuvor geöffnete Oberfläche darf nicht sichtbar bleiben. „Sicherung laden“ muss ausdrücklich den vorherigen gültigen Stand verwenden. Modal gesperrte F5/F9-/Pause-Aktionen dürfen nicht ausgeführt werden.
- Baustelle am Kommandozentrum mit abgetrenntem Materiallager: Ablehnung ohne Reservierung; nach echter Wegeanbindung muss dieselbe Ware genau einmal angeliefert werden. KI-Handelszusagen dürfen nicht dauerhaft durch automatisch neu vergebene Versorgungsfahrten blockiert werden.
- Windows-Installer und ZIP vergleichen, aus der isolierten Testinstallation starten und anschließend deinstallieren. Start-/Endprofil, Komponentenzeit, Darstellung und echter Prozess-Arbeitssatz mit Hardware und Objektzahlen protokollieren. Physische Bedienung und subjektive Bewertung separat kennzeichnen.

## TEST-030 Sternauswahl und Gürtelannäherung

- **Grundlage:** D-034, T-051, GUI-010/011.
- In allen Layouts den Stern über dieselbe Bildschirmprojektion wie beim Mausklick auswählen. Eigene Infokarte, Porträt, G2-V-Typ und Referenzwerte müssen erscheinen; Sterndetails zeigen Masse, Radius, Temperatur und Leuchtkraft. Keine Oberflächenaktion für den Stern. Eine anschließende Planetenauswahl ersetzt die Sternauswahl.
- Modale Einstellungen und HUD-Flächen blockieren Sternauswahl. Alle Auswahl-/Zoomaktionen lassen den vollständigen gespeicherten Simulationszustand unverändert.
- Weichen Staubring in Systemübersicht und nach Kameradrehung kontrollieren. Beim Heranzoomen tritt der Ring zurück; Nahansicht zentriert den einzelnen dreidimensionalen Brocken einschließlich seiner optischen Bahnneigung. Auswahlmarkierung und Beschriftung dürfen den größeren Brocken nicht überdecken.

## TEST-029 Größenverhältnisse, Sonnenkorona und Asteroidenabbau

- **Grundlage:** D-033, T-048 bis T-050, GUI-010, SPACE-011, ECO-015; zusätzliche Arbeit auf M7, kein Abschluss von M8.
- Mehrere Seeds erzeugen sowohl Systeme mit als auch ohne Gürtel. Derselbe Seed erzeugt denselben Zustand. Gürtel schneiden keine planetaren Peri-/Apoapsisbereiche, auch nach Hinzufügen von Helios. Speichern, Laden und Ansichtswechsel würfeln keine Vorkommen neu.
- Planetenkugeln erreichen maximal den halben Sternradius; Mond kleiner als 30 Prozent des Hauptplaneten, tatsächliche Asteroiden-Mesh-Ausdehnung auf ergänzenden Nutzerwunsch kleiner als 25 Prozent des Monddurchmessers. Bahnen, Schiffe und Auswahlziele bleiben deckungsgleich.
- Ein Schiff auf ein freies Ziel jenseits des Sterns schicken. Für beide im Kontextmenü wählbaren Seiten den dreidimensionalen Koronaabstand, die Rückkehr zur Zielebene und den Verlauf der Flugvorschau kontrollieren. Während des Vorbeiflugs speichern und laden. Schiffshöhe, vertikale Geschwindigkeit und gewählte Seite bleiben erhalten.
- Korona mittig, seitlich verschoben und mit gedrehter Kamera prüfen: GPU-Pixelvergleich der Leuchtstärke links/rechts des Sterns, zusätzlich sichtbare Systembilder. Kein einseitiger Lichtsaum zur Bildschirmmitte.
- Unaufgeklärte Asteroiden zeigen keine Bestände. Fremde, beschäftigte oder ungeeignete Schiffe sowie fehlende Technologie, erschöpfte Vorkommen und volle Häfen werden abgewiesen. Bei mehreren Häfen wird der ausdrücklich gewählte Hafen reserviert.
- Zwei Frachter können dieselbe endliche Lagerstätte nicht überbuchen. Teilabbau befindet sich wirklich an Bord, senkt den Restbestand und erhöht den gemeinsamen Abbauzähler genau einmal. Anflug, Abbau, Rückflug und zeitabhängige Hafenentladung sind getrennte Phasen.
- Abbruch nach Teilabbau, Schiffszerstörung und Hafenbesitzwechsel geben nur offene Reservierungen frei. Fracht bleibt an Bord, wird physisch zurückgeführt oder als Verlust verbucht; ein feindlicher Hafen erhält keine Ware.
- Während Abbau, Rückflug und Entladung speichern/laden und die identische Fortsetzung prüfen. Manipulierte Reservierungen, Ladungen und Verweise ablehnen. Echte V10-Datei migrieren und alle bisherigen Daten unverändert nachweisen.
- Drei GUI-Layouts auf isoliertem Desktop kontrollieren, einschließlich Hafenwahl, Ladungsanzeige und Bestandsänderung. Kein Screenreader, kein Computer-Use und keine Eingaben auf dem Arbeitsdesktop.

## TEST-028 Planetentypen, Luftfracht und Oberflächenkamera

- **Grundlage:** D-032, T-045 bis T-047, SPACE-006/009/010, ECO-014, GUI-009, RES-001; zusätzliche Arbeit auf M7, kein Abschluss von M8.
- **Welten:** Neue Partie enthält alle sechs Typen mit plausibler Sternentfernung und verschiedenen Radien. Neue Karten besitzen 616 Waben; Ozeankarten mehr Wasser als Land. Wasserkacheln verweigern Straßen, Gebäude und Bodenbewegung; eine Inselgründung kann regulär ausbauen.
- **Gas:** Ein echtes Kolonieschiff gründet einmalig eine Station und überträgt seine Ladung. Keine Straßen/Vorkommen; Bodenminen/Mauern/Tore werden auch über direkte Core-Befehle abgelehnt. Entfernte Plattformbaustellen bekommen bezahlte Ladung durch begrenzte Drohnen. Abbruch führt bewegte Fracht physisch zurück. Ein Speichern mitten im Flug erhält die exakte Fortsetzung und alle Reservierungen.
- **Darstellung:** Im realen Player sichtbare Texturen auf jeder festen Oberfläche; Gas zeigt Wolken unter schwebenden Plattformen und keine Räder. Screenshots aller Biome, Rotation und Verschiebung. Rechte Ziehgeste verändert keinen vollständigen Simulationssnapshot; ein kurzer Rechtsklick mit ausgewählter Einheit erzeugt genau einen Befehl beim Loslassen. Menü-/HUD-Flächen bleiben gesperrt.
- **Migration:** Echte V9-Datei laden; außer neuer Typzuordnung/Schema bleiben sämtliche gespeicherten Felder identisch, einschließlich Kartengröße, Ressourcen, Flotten und Bahnen. Neue Prüfkarte separat kennzeichnen; keine gesetzten Vorräte im normalen Spiel.
- **Prüfung:** Core-Suite, Unity-Windows-Build und tatsächliche GUI auf isoliertem Windows-Desktop in zwei Auflösungen. Ergebnis und Prüfgrenzen: [PLANETENTYPEN_NACHWEIS](PLANETENTYPEN_NACHWEIS.md).

## TEST-027 Freie Kamera, Tiefenparallaxe und Keplerbahnen

- **Regeln:** GUI-003/008, SPACE-001 bis SPACE-003, CORE-007/008; D-031.
- **Gegeben:** Ein System mit bekannten Planeten, Mond und ausgewähltem eigenen Schiff; eine echte alte V8-Sitzung.
- **Wenn:** In allen Layouts die Kamera rechtsgezogen, zurückgesetzt und gedreht wird; anschließend kurze Rechtsklickbefehle und ein expliziter Zielmodus verwendet werden. Bahnpositionen werden über eine volle Periode und in gleich langen Zeitintervallen verglichen; die alte Sitzung wird geladen.
- **Dann:** Ziehen versetzt den Fokus und löst keinen Flug aus. Kurzer Rechtsklick führt erst beim Loslassen einen Befehl aus oder bricht einen aktiven Zielmodus ab. GUI-Flächen starten keine Kamerageste. Sterne in geringerer Kameratiefe verschieben sich stärker als weit entfernte, beide deutlich schwächer als die Spielwelt. Drehung verändert auch das Hintergrundbild; Pos1 zentriert den Stern. Kameragesten erhalten den vollständigen Simulationszustand. Eigenrotation ist vorhanden und in Pause angehalten.
- **Bahnen/Save:** Peri-/Apoapsis liegen auf einer Ellipse mit dem Bezugskörper im Brennpunkt. Überstrichene Flächen pro Zeit sind gleich, Periapsisgeschwindigkeit ist höher und `T²/a³` konstant. V8-Migration bewahrt die aktuelle Position aller Welten sowie sämtliche nichtorbitalen Werte; anschließendes Save/Load setzt exakt fort.
- **Bildkontrolle:** Hintergrund nach Drehung und Verschieben, kurze Namensschilder und ausbleibendes Mauszeiger-Popup im tatsächlichen isolierten Player. [Nachweis](KAMERA_ORBIT_NACHWEIS.md).

## TEST-026 Auswahlkarten, Navigation und Flugbefehle

- **Regeln:** GUI-001 bis GUI-004 und GUI-007; CORE-007/008; D-030.
- **Gegeben:** Eine pausierte Partie mit bekannten Welten, einer aufgebauten Kolonie und einem eigenen flugfähigen Schiff.
- **Wenn:** In allen drei Layouts Planet und Gebäude ausgewählt, Auswahlkarten geschlossen, Verwaltungsbereiche geöffnet und ein Flugziel über die Oberfläche gesetzt werden.
- **Dann:** Planetenauswahl bleibt im System; die Oberflächenaktion öffnet genau die ausgewählte Welt. B/C zeigen kompakte Karten, deren Fläche Welteingaben sperrt und nach dem Schließen wieder freigibt. Kopfzeile, Karte und modale Einstellungen lösen keinen Flug aus und verbrauchen keinen wartenden Zielbefehl. Ein gültiges Weltziel verlässt den Zielmodus und erreicht die gemeinsame Simulationswarteschlange. Reine Navigation erhält den vollständigen Spielzustand.
- **Bildkontrolle:** Alle drei System-/Oberflächenansichten, aufgebaute Kolonie, Flottenauswahl, Einstellungen und Menü in 1440 × 900 und 1280 × 720. Konzepttafel und tatsächliche Playerbilder getrennt ausweisen. [Nachweis](GUI_WELTRAUM_NACHWEIS.md).

## TEST-025 Räumliche Darstellung und Relief

- **Regeln:** GUI-003 bis GUI-006, CORE-007/008; D-029 und T-037.
- **Gegeben:** Eine aufgebaute Kolonie auf reliefiertem Hexgelände, Bodentruppen und ein flugfähiges Kolonieschiff.
- **Wenn:** Kamera bei 45°, 135°, 225° und 315° um die Kolonie dreht und geneigt wird, danach Fahrzeug und Schiff über normale Befehle bewegt werden.
- **Dann:** Räumliche Seiten/Rückseiten der Modelle sind sichtbar. Auswahl trifft die vorderste sichtbare Geländewabe; verdeckte Punkte werden nicht vorausgesetzt. Straßen und Bodenmodelle folgen der Höhe. Fahrzeug- und Schiffsvorderseite zeigen entlang ihrer realen Bewegung; Pause und Kameradrehung verändern die Ausrichtung nicht. Der vollständige Simulationszustand bleibt durch reine Kameraänderungen identisch.
- **Relief:** Erneutes Öffnen einer Welt erzeugt dieselbe Höhe; Berge und Täler besitzen nachweislich unterschiedliche Y-Koordinaten. Die bisherigen Hexwege/Sperrfelder und Bestandsprüfungen gelten unverändert.
- **Prüfung:** Isolierter regulärer Player mit Bildern einschließlich GUI und programmgesteuerten Controllerbefehlen; keine globalen Eingaben, kein Screenreader/Computer-Use. Die Bildtreue zur Konzeptreferenz wird separat beurteilt und nicht aus bestandenen Funktionstests abgeleitet. [Nachweis](3D_GRAFIK_NACHWEIS.md).

Diese Szenarien übersetzen die Spielregeln in beobachtbare Nachweise für Codex. Sie sind Prüfvorlagen, keine bereits vorhandenen oder ausgeführten Laufzeittests. Verbindliche Regeln stehen in [GAME_DESIGN](GAME_DESIGN.md), [AI_DIPLOMACY](AI_DIPLOMACY.md) und [TECHNICAL_ARCHITECTURE](TECHNICAL_ARCHITECTURE.md). Die Umsetzung erfolgt nach [IMPLEMENTATION_PLAN](IMPLEMENTATION_PLAN.md).

## Durchführung und Ergebnisprotokoll

Jeder Nachweis nennt Paket, Regel-IDs, Spiel-/Definitionsversion, Szenario, Seed, Anfangszustand, Befehle, erwartetes Ergebnis und tatsächliches Ergebnis. Für KI-Tests werden Planungsintervalle und erlaubtes Zeitfenster vor dem Test festgelegt. Eine beliebig lange Wartezeit gilt nicht als Erfolg.

Automatisierte Prüfungen eignen sich für Mengen, Rechte und Zustandswechsel. Sichtbare Abläufe müssen zusätzlich manuell auf Lesbarkeit, verständliche Warnungen und Bedienbarkeit geprüft werden. Szenariostartbestände sind explizite Testdaten und keine kostenlosen Produktionsregeln für normale Fraktionen.

Alle hier genannten Zeit-, Kapazitäts- und Materialwerte sind lokale Testeingaben. Sie legen keine endgültige Spielbalance fest. Fehlende Werkzeuge, nicht verfügbare Plattformen und nicht ausgeführte Prüfungen bleiben als solche gekennzeichnet.

## Referenzkarten

| Karte | Aufbau | Zweck |
|---|---|---|
| F01 Wirtschaft | Eine Kolonie, Mine, Verarbeitung, zwei Lager, zwei mögliche Straßenwege | Vorräte, Baustellen, Produktionspausen und Erreichbarkeit |
| F02 Transport | Zwei Oberflächen und ein Mond mit bewegten Bezugspunkten, Frachter und Raumhäfen | Orbits, physische Lieferung, Kapazität und Ansichtswechsel |
| F03 Invasion | Zwei Fraktionen, Verteidigung mit zwei Zugängen, alternative Landefläche, reale Transportflotte | Tower Defense, Landung, Besetzung, Nachschub und Rückzug |
| F04 Diplomatie | Drei Fraktionen mit eigenen Beständen und Stationierungsflächen | Handel, getrennte Rechte, Zusagen und Koalitionsänderungen |
| F05 Vollständige Partie | Ein Stern, drei Startwelten, zwei Monde, Spieler und zwei KI, Sprungtorprojekt | Gesamter Spielkreislauf und gemeinsamer Sieg |

Die Karten sind zunächst Spezifikationen. Ihre ausführbaren Szenariodaten werden im jeweiligen Paket angelegt und versioniert. Erreichte Teilmeilensteine dürfen noch nicht vorhandene Nachbarsysteme durch explizite Fixtures vorbereiten, aber nicht als fertig ausgegeben werden.

## TEST-001 Gemeinsame Zeit und Pause

### Ergänzende Darstellungsprüfung GUI-001 bis GUI-004

In einer pausierten Partie alle drei Layouts wechseln, Einstellungen erneut laden und nach jedem Wechsel den vollständigen serialisierten Simulationszustand vergleichen. Die Auswahl einer Wabe muss weiterhin dieselbe Zelle ergeben. Kopfzeile und geöffnete Einstellungen dürfen keine Welteingabe zulassen. Ungültige Layoutwerte müssen auf einen verwendbaren Standard zurückfallen. Für Oberfläche und System je Layout sowie Einstellungen echte Playerbilder prüfen; Bauvorschaubilder aus den tatsächlichen Modellen erzeugen. Die bestehenden Core- und Playerprüfungen bleiben erforderlich. Werkzeuge und konkrete Ergebnisse stehen in [GUI_GRAFIK_NACHWEIS](GUI_GRAFIK_NACHWEIS.md).

- **Pakete:** P02, später P08 und P19. **Regeln:** CORE-007, CORE-008, ARCH-001, ARCH-010.
- **Gegeben:** Zwei Orte mit identischem zeitabhängigem Vorgang; einer ist sichtbar.
- **Wenn:** Eine feste Zahl Simulationsschritte einmal mit und einmal ohne Ansichtswechsel durchlaufen wird.
- **Dann:** Beide Läufe besitzen dieselben Mengen und Fortschritte. Kamera und Renderbildrate verändern die Simulation nicht.
- **Zusatz:** In Pause verändern sich weder Produktion noch Bewegung, Forschung, Schaden oder Vertragsfristen. Eingereihte Befehle dürfen sich ändern; sie werden nach Fortsetzen geordnet und erneut validiert.

## TEST-023 Wabenraster und Spielstandübernahme

- **Pakete:** P03, P04, P06, P07, P12. **Regeln:** SURFACE-001/005, COMBAT, INV-003, ARCH-002/005.
- **Gegeben:** Gerade und ungerade Hexzeilen, Randfelder, ein laufender Kurier, ein Bodenweg und ein alter V5-Spielstand.
- **Wenn:** Jede der sechs Kanten ausgewählt und überquert wird, Straßen schräg anschließen, Deckung/Sicht geprüft und zwei Träger zu Landungen befohlen werden.
- **Dann:** Maus-/Kameraprojektion und sichtbare Wabe stimmen überein; sechs gleich lange Nachbarschritte, keine Verbindung über nicht benachbarte Quadratdiagonalen. Bau erhält reale Lieferungen. Sicht und Deckung folgen den Hexzellen. Sieben Landezellen werden geprüft und exklusiv reserviert.
- **Spielstand:** Migration verändert außer der Schemaversion keine Bestände, Kennungen oder gespeicherten Wege. Fortsetzung und erneutes Save/Load sind reproduzierbar; neue Regelentscheidungen verwenden Hexgeometrie.
- **Nachweis:** Acht Core-Szenarien plus Kamera-Picking im fensterlosen Player, [HEXRASTER_NACHWEIS](HEXRASTER_NACHWEIS.md).

## TEST-002 Lokale Waren und Produktionsunterbrechung

- **Pakete:** P04, P05. **Regeln:** SURFACE-005, ECO-002, ECO-005, ECO-006.
- **Gegeben:** Das Testrezept verbraucht 2 Erz und erzeugt 1 Metall; ein erreichbares Lager enthält 10 Erz. Ein anderes, unerreichbares Lager besitzt zusätzliche Ware.
- **Wenn:** Ein Zyklus gestartet, durch Energieausfall pausiert und anschließend fortgesetzt wird.
- **Dann:** Insgesamt werden genau 2 Erz verbraucht und genau 1 Metall erzeugt. Kein zweiter Verbrauch beim Fortsetzen; kein Zugriff auf unerreichbare Ware.
- **Zusatz:** Voller Ausgaberaum verhindert einen neuen Zyklus. Abbruch und Zerstörung beachten die ausgewiesene Rückgewinnungsregel und duplizieren keine Menge.

## TEST-003 Reservierungen und paralleler Bedarf

- **Pakete:** P09. **Regeln:** LOG-003, LOG-004, ARCH-011.
- **Gegeben:** Eine Quelle besitzt 100 Metall und schützt 20 als Eigenreserve. Zwei Ziele und passende Frachter fordern je 60 Metall an.
- **Wenn:** Beide Aufträge im selben Planungszyklus verarbeitet und anschließend erneut ausgewertet werden.
- **Dann:** Insgesamt sind höchstens 80 Metall reserviert; kein Lagerplatz und Frachtraum ist überbucht. Wiederholte Auswertung bestellt bereits zugesagte Mengen nicht doppelt.
- **Zusatz:** Aufträge bleiben unter den getesteten Grenzwerten, wenn ein Ziellager währenddessen gefüllt wird oder ein Träger wegfällt.

## TEST-004 Abbruch und Verlust echter Fracht

- **Pakete:** P09, P11. **Regeln:** LOG-012, LOG-013, ARCH-011.
- **Gegeben:** Ein Auftrag über 40 Metall und bekannte Startmengen aller Inventare.
- **Wenn:** Der Auftrag vor Beladung abgebrochen wird.
- **Dann:** Reservierungen sind frei; die Ware ist unverändert am Ursprung.
- **Wenn:** Derselbe Ablauf nach tatsächlicher Beladung abgebrochen oder der Träger zerstört wird.
- **Dann:** Bei Abbruch bleibt die Ware im Träger bis zur realen Entladung. Bei Zerstörung wird sie genau einmal als Verlust erfasst. Es gibt keine Rückerstattung am Ursprungsort.
- **Zusatz:** Nach feindlicher Hafenübernahme wird eine bereits laufende Lieferung neu bewertet, statt automatisch an den Gegner zu entladen.

## TEST-005 Bewegte Ziele und Hintergrundsimulation

- **Pakete:** P08, P09, P11. **Regeln:** SPACE-002, SPACE-003, CORE-007, ARCH-012.
- **Gegeben:** Ein Frachter fliegt zu einem Mond, der seinen Planeten umkreist. Ein zweiter Ort produziert oder kämpft.
- **Wenn:** Der Spieler mehrfach die Oberfläche und Raumansicht wechselt.
- **Dann:** Der Frachter erreicht den bewegten Zugang ohne manuelle Nachsteuerung. Der Hintergrundvorgang erzielt bei demselben Befehlsablauf dasselbe Ergebnis wie unter durchgehender Beobachtung.

## TEST-006 Erreichbare Forschung und Wiederaufbau

- **Pakete:** P05, P10, P21. **Regeln:** SPACE-007, ECO-004, ECO-007, RES-001, RES-003, RES-005, RES-006.
- **Gegeben:** Heimatwelt mit regulären Anfangsressourcen und ohne importierte Kristalle.
- **Wenn:** Grundversorgung, Ersatzfrachter, Kolonisierung und einfache Belagerungsfähigkeit aufgebaut werden.
- **Dann:** Kein Schritt setzt Kristalle oder eine erst durch sich selbst freigeschaltete Fähigkeit voraus. Ein späteres Projekt mit Probe beginnt erst nach deren tatsächlicher Anlieferung zum Forschungsstandort.
- **Zusatz:** Verlorene Frachter lassen sich lokal ersetzen. Der Technologiegraph hat keine Zyklen oder fehlenden Definitionsverweise. Ein freigeschaltetes Schiff braucht weiterhin Werft, Zeit und Material.
- **Gründungsprüfung ab P08:** Ein regulär gebautes Kolonisationsschiff gründet genau eine Kolonie aus seinen tatsächlichen Anfangsbeständen. Wiederholung oder ein inzwischen besetztes Ziel erzeugen keine zweite Kolonie. Siehe SPACE-008 und SPACE-009.

## TEST-007 Mauern, Gegenmittel und Versorgung

- **Pakete:** P06, P07. **Regeln:** DEF-001, DEF-002, DEF-005, DEF-007, LOG-009, LOG-010.
- **Gegeben:** Eine versorgte Stellung, geschlossener zerstörbarer Mauerabschnitt und zwei mögliche Angriffsrichtungen.
- **Wenn:** Ein geeigneter Angreifer aufklärt und entweder einen Durchbruch oder einen Artillerieangriff ausführt.
- **Dann:** Die Stellung ist taktisch überwindbar; keine Einheit wird durch Hindernisse teleportiert. Die Verteidigung kann mit Reserven reagieren.
- **Zusatz:** Unterbrochener Nachschub reduziert die tatsächlichen Vorräte. Nach Verbrauch kann die betroffene Waffe nicht weiterfeuern. Eine neue Baustelle ist während der Bauzeit angreifbar und nicht sofort kampfbereit.

## TEST-008 Identität geladener Bodentruppen

- **Pakete:** P12, P19. **Regeln:** COMBAT-004, LOG-011, LOG-012, ARCH-007.
- **Gegeben:** Vier Bodeneinheiten mit verschiedenen IDs und dokumentierten Schäden, Munitionswerten und Eigentümern.
- **Wenn:** Vier Einheiten verladen, zwei entladen und der Träger anschließend zerstört wird.
- **Dann:** Zwei Einheiten stehen mit denselben IDs am Ziel; die übrigen zwei gelten als vernichtet. Keine der vier ist zusätzlich am Ursprung vorhanden. Schäden und Munition werden beim Ortswechsel nicht zurückgesetzt.
- **Zusatz:** Wiederholte Verarbeitung desselben Lade-/Entladebefehls erzeugt weder Kopien noch einen zweiten Verlust.

## TEST-009 Landung, Flak und unterbrochener Nachschub

- **Pakete:** P12, P13. **Regeln:** INV-001, INV-006, INV-011, DEF-004, LOG-010.
- **Gegeben:** Eine aufklärbare Invasionsflotte, Bodenflugabwehr und eine alternative Landefläche.
- **Wenn:** Ein Transporter absteigt und seine zweite Welle im All abgefangen wird.
- **Dann:** Flak wirkt nur in ihren gültigen Übergangsphasen. Bereits entladene Truppen bestehen weiter, benötigen anschließend ihre örtlichen Vorräte und dürfen nur mit vorhandenen Transporten evakuiert werden.
- **Manuell:** Aufklärung, Warnung und Abstieg lassen den Verteidiger sinnvoll reagieren; die Ursache einer gescheiterten Landung ist sichtbar.

## TEST-010 Eroberung und fortbestehender Widerstand

- **Pakete:** P13. **Regeln:** INV-007 bis INV-010, COMBAT-009.
- **Gegeben:** Ein Planet mit Verwaltung, Versorgungspunkt, zivilem Bezirk und verbliebenen Verteidigern.
- **Wenn:** Nur der Orbit gewonnen oder die Verwaltung nur beschossen wird.
- **Dann:** Der Planet wechselt nicht automatisch den Besitzer.
- **Wenn:** Berechtigte Infanterie die Verwaltung tatsächlich sichert und einen gültigen erreichbaren Versorgungspunkt hält.
- **Dann:** Der strategische Besitz wechselt gemäß Operationszuordnung. Lagerbestände bleiben real; verbliebene Verteidiger bleiben bestehen. Versteckte Einheiten außerhalb des Sicherungsbereichs blockieren nicht pauschal die Übernahme.
- **Zusatz:** Zerstörte notwendige Kontrollanlagen lassen sich nach den Spielregeln wieder nutzbar machen; keine dauerhaft uneroberbare Ruine.

## TEST-011 Sichtgrenzen und identische Befehlsrechte

- **Pakete:** P03, P06, P14. **Regeln:** SPACE-005, COMBAT-005, AI-002, ARCH-003, ARCH-008.
- **Gegeben:** Zwei identische beobachtbare Welten; nur in einer existiert zusätzlich ein ungesehener gegnerischer Turm.
- **Wenn:** Dieselbe KI mit identischem Zufallszustand ihre nächste Entscheidung trifft.
- **Dann:** Die zusätzliche geheime Tatsache verändert weder ihr Wissensmodell noch eine darauf gestützte Entscheidung. Nach zulässiger Aufklärung darf der Plan abweichen.
- **Zusatz:** Spieler und KI erhalten für denselben unberechtigten Befehl denselben Ablehnungsgrund. Ein Angriff auf eine letzte bekannte Position verfolgt kein verborgenes bewegtes Ziel.

**M6-Nachweis zu TEST-011:** Gleiche Beobachtung und nächste Entscheidung trotz ungesehenem Turm; abgetrennte Daten verändern keine Originalinventare. Letzte Sichtungen aktualisieren sich erst nach erneuter Aufklärung. Siehe [M6_NACHWEIS](M6_NACHWEIS.md).

## TEST-012 KI erkennt den tatsächlichen Engpass

- **Pakete:** P14. **Regeln:** AI-001, AI-004, AI-005.
- **Gegeben:** Ausreichende Metallproduktion; Transportleistung liegt unter dem bekannten Verbrauch. Eine zweite Testvariante besitzt ausreichend Frachter, aber zu wenig Produktion.
- **Wenn:** Die KI innerhalb des festgelegten Planungsfensters reagiert.
- **Dann:** Die gewählte Maßnahme passt zur jeweiligen Ursache, etwa Transportkapazität erhöhen oder Verbrauch senken im ersten Fall, Produktion erschließen im zweiten. Aufträge kosten reale Ressourcen.
- **Nachweis:** Entscheidungsprotokoll nennt Wissen, Engpass, Alternative und tatsächlich ausgeführten Befehl.

**M6-Nachweis zu TEST-012:** Unterbrochene Straße wird innerhalb zehn Simulationssekunden wieder verbunden; bei ausgelasteten Kurieren und zwölf offenen Lieferungen stoppt optionale Elektronikverarbeitung. Grundaufbau/Reserven und Forschung werden mit drei Seeds in jeweils 20 Minuten geprüft; friedliche echte Besiedlung mit Seed 23 innerhalb 40 Minuten.

## TEST-013 KI passt eine Invasion an

- **Pakete:** P15. **Regeln:** AI-007, AI-008, AI-009.
- **Gegeben:** Ein aufgeklärter Turmriegel stoppt die erste Armee. Ein anderer Landeort oder ein erreichbares Belagerungsmittel ist verfügbar.
- **Wenn:** Die KI den nächsten Versuch plant.
- **Dann:** Sie ändert den begründeten Plan, beschafft passende Kräfte, wartet auf echte Verstärkung oder bricht ab. Kein identischer endloser Angriff und keine kostenlose zweite Armee.
- **Zusatz:** Fehlende Transportplätze verhindern einen verfrühten Start. Beim Rückzug werden Operationen und Reservierungen bereinigt; die Einheiten müssen tatsächlich zurückfahren oder abgeholt werden.

**M6-Nachweis zu TEST-013:** Sichtbare Turmstellung verändert Landeplanung; ohne Träger kein Start. Rückzug mit beschädigtem realem Träger und Freigabe der Zuweisungen geprüft. Eine separat vorbereitete endliche Operationsfixture erreicht innerhalb 120 Sekunden die tatsächliche Eroberung. Das ist kein garantierter Sieg aus normalen Anfangsmitteln; [M6_NACHWEIS](M6_NACHWEIS.md).

## TEST-014 Verträge trennen Handel und Militärrechte

- **Pakete:** P16. **Regeln:** DIP-001 bis DIP-005.
- **Gegeben:** Ein Handelsvertrag und ziviler Hafenzugang zwischen zwei friedlichen Fraktionen, aber kein militärisches Stationierungsrecht.
- **Wenn:** Ein Träger Handelsware liefert und zugleich Truppen ausladen möchte.
- **Dann:** Der zulässige Handel wird abgewickelt; die Truppenlandung bleibt mit verständlichem Grund gesperrt. Material wird erst beim tatsächlichen Übergang gutgeschrieben.
- **Zusatz:** Ein selbst begonnener Angriffskrieg zieht unbeteiligte Vertragspartner nicht automatisch in den Krieg.
- **Kriegszustand:** Nach DIP-011 beginnt eine vertragslose Paarung ohne gegenteilige Szenariovorgabe friedlich. Angriff benötigt eine bewusste Kriegserklärung; eine gültige feindliche Landung benötigt anschließend kein Stationierungsrecht des Verteidigers. Waffenstillstand beendet Angriffsaufträge und erzeugt nach Ablauf keinen automatischen Krieg.

## TEST-015 Zusagen und gemeinsame Eroberung

- **Pakete:** P17. **Regeln:** DIP-006, AI-007, INV-008.
- **Gegeben:** Zwei Koalitionsmitglieder planen eine Invasion und vereinbaren Fraktion A als künftigen Eigentümer. Die Infanterie von B erreicht die Verwaltung zuerst; B stellt auch den Landekopf.
- **Wenn:** Beide die realen Sicherungs- und Versorgungsbedingungen gemeinsam erfüllen.
- **Dann:** A erhält die vereinbarte strategische Kontrolle. B behält seine Einheiten. Vereinbarte Versorgungsrechte erlauben die Operation; dieselbe Eskorte wird nicht gleichzeitig einer unvereinbaren zweiten Operation zugesagt.
- **Zusatz:** Ein notwendiger Planabbruch wird mit Grund gemeldet und gibt Zusagen frei.

## TEST-016 Koalitionsende und Räumung

- **Pakete:** P17. **Regeln:** AI-003, DIP-008, DIP-009.
- **Gegeben:** Berechtigt stationierte Truppen auf fremder Oberfläche und geteilte Koalitionssicht.
- **Wenn:** Mitgliedschaft und Stationierungsrechte wirksam enden.
- **Dann:** Neue Sichtdaten werden nicht weiter geteilt. Die betroffenen Kontingente besitzen eine sichtbare Räumungsphase und können nicht sofort aus der Basis heraus angreifen. Gastgeber greifen sie während ihres örtlichen geschützten Abzugs ebenfalls nicht an.
- **Zusatz:** Die Schutzphase erfasst keine neuen Invasionstruppen und keine externen Angriffsflotten. Nach Ablauf gelten normale Beziehungen; Einheiten werden nicht gelöscht.

## TEST-017 Gemeinsamer und friedlicher Sieg

- **Pakete:** P18, P21. **Regeln:** WIN-001, WIN-002, WIN-003, WIN-005, WIN-006.
- **Gegeben:** Koalition aus Spieler und KI; Toreigentümer besitzt die nötige Forschung, alle Beiträge stammen aus realen Beständen.
- **Wenn:** Komponenten geliefert und Betriebsbedingungen während der ganzen Aktivierung erfüllt werden.
- **Dann:** Alle gültigen Teilnehmer gewinnen gemeinsam. Ein verborgener gegnerischer Aufklärer verhindert das Ergebnis nicht.
- **Zusatz:** Dieselbe Prüfung funktioniert, wenn sich alle Parteien friedlich zusammenschließen; der Zusammenschluss selbst ersetzt den Projektbau nicht.

## TEST-018 Änderung im letzten Siegschritt

- **Pakete:** P18. **Regeln:** WIN-003, WIN-004, WIN-005, ARCH-010.
- **Gegeben:** Eine Toraktivierung steht unmittelbar vor Abschluss.
- **Wenn:** Im letzten Tick die Mitgliedschaft wechselt, die erforderliche Kontrolle verloren geht oder die Betriebsversorgung ausfällt.
- **Dann:** Die laufende Aktivierung bricht vor der Siegauswertung ab und ihr Fortschritt wird zurückgesetzt. Tatsächlich erhaltene Anlagen und unverbrauchte Vorräte werden nicht erneut erzeugt oder gelöscht.
- **Zusatz:** Ein zulässiger Neustart prüft alle Voraussetzungen erneut. Zwei unabhängige gültige Abschlüsse im selben Tick verwenden die dokumentierte Regel für gemeinsamen Szenarioerfolg.

## TEST-019 Niederlage und Wiederaufbaumöglichkeit

- **Pakete:** P18. **Regeln:** WIN-007.
- **Gegeben:** Varianten mit einer zweiten Kolonie, einem vollständig ausgerüsteten Kolonieschiff samt legalem Ziel oder nur einem Aufklärer.
- **Wenn:** Die bisherige Hauptstadt verloren geht.
- **Dann:** Die ersten beiden Varianten bleiben im Spiel. Ohne Kolonie und tatsächliche Neugründungsmöglichkeit scheidet die Fraktion aus; ein Aufklärer genügt nicht. Besitz- und Vertragsfolgen folgen den Szenarioregeln.
- **Abwicklung:** Ein zusätzlicher Fall enthält eine Restflotte, Ladung, eine Reservierung und eine gemeinsame Operationszusage. Nach WIN-008 erfolgt die Bereinigung genau einmal; keine kostenlose Warenrückgabe, kein weiterer Flottenauftrag und keine verwaiste Zusage. Ein verbleibendes neutrales Gebäude behält nur seinen tatsächlichen Bestand.

## TEST-020 Speichern an kritischen Übergängen

- **Pakete:** P03 fortlaufend, P19. **Regeln:** ARCH-007, ARCH-011, ARCH-014, AI-012, DIP-002.
- **Gegeben:** Je ein Zustand während Beladung, Flug, Abstieg, Besetzung, Vertragskündigung und Toraktivierung.
- **Wenn:** Gespeichert, geladen und derselbe Befehlsablauf fortgesetzt wird.
- **Dann:** Mengen, IDs, Eigentum, Fristen, Wissensstand, Zusagen und Fortschritt bleiben korrekt. Keine duplizierte Fracht oder verlängerte Frist. Ergebnisse entsprechen dem Vergleichslauf ohne Laden auf derselben Testlaufzeit.
- **Zusatz:** Inkompatible oder beschädigte Speicherstände werden verständlich abgewiesen; der vorherige gültige Stand bleibt erhalten. D-041 hebt während der Entwicklung die Pflicht auf, sämtliche älteren Formate weiterhin laden zu können; unveränderte Dateien und die Integrität des unterstützten aktuellen Formats bleiben erforderlich.

## TEST-021 Bedienung und Plattformnachweis

- **Pakete:** P20. **Regeln:** CORE-009 bis CORE-012, ARCH-015, ARCH-016.
- **Gegeben:** Vereinbarte Zielplattform und Hardware sowie das in M0 festgehaltene Lastprofil.
- **Wenn:** Der exportierte Build gestartet und die relevanten Aktionen mit dem vereinbarten Eingabegerät durchgeführt werden.
- **Dann:** Auswahl, Bau, Befehle, Ansichtswechsel, Pause, Warnungen und Speichern funktionieren. Leistungswerte werden getrennt für Simulation, KI und Darstellung erfasst und gegen die zuvor vereinbarten Budgets geprüft.
- **Nachweis:** Plattform, Build, Gerät, Szenariogröße und Messmethode dokumentieren. Nicht ausgeführte Exporte bleiben ungeprüft; kein Ersatz durch einen schnellen leeren Editorbildschirm.

## TEST-022 Vollständige Partie mit mehreren Computerfraktionen

- **Pakete:** P21. **Regeln:** CORE-001 bis CORE-003, AI-010, DIP-006, WIN-005.
- **Gegeben:** F05 ohne kostenlose Verstärkungswellen oder versteckte KI-Ressourcen.
- **Wenn:** Ein regulärer Durchlauf bis zum Szenarioende und ein gezielter kooperativer Durchlauf gespielt werden.
- **Dann:** Beobachtbar sind Aufbau, Forschung, physischer Transport, Raumkampf, eine Bodeninvasion, vorbereitete Verteidigung, Anpassung der KI und ein erfülltes Szenarioziel. Im kooperativen Durchlauf setzt ein Partner eine konkrete Zusage um und gewinnt gemeinsam mit dem Spieler.
- **Zusatz:** KI-Fraktionen handeln auch untereinander. Ein Konvoiverlust erlaubt wirtschaftlichen Wiederaufbau, sofern die eigene Grundversorgung erhalten blieb. Subjektive Verständlichkeit und taktische Wahlmöglichkeiten werden separat protokolliert.

## Lokaler M5 Nachweis vom 24. November 2026

P11–P13 sind in Produktversion 1.0.5 implementiert und automatisiert geprüft. [M5_NACHWEIS](M5_NACHWEIS.md) ordnet 74 Core-Tests, erfolgreichen Windows-Build und 103 grafische Einzelprüfungen mit 14 Bilddateien den Transport-, Raumkampf-, Landungs-, Eroberungs- und Speicherregeln zu. Die vollständige manuelle Bedienungsabnahme und die verpflichtende GitHub-Unity-Prüfung bleiben offen. Auf Nutzeranweisung keine Screenreader-/Computer-Use-Tests und keine weiteren sichtbaren Tests auf dem laufenden Arbeitsdesktop. Die bisherige Grafikabnahme erfolgte vor dieser Einschränkung; Wiederholungen benötigen eine isolierte Sitzung.

## Ausgeführter M4 Nachweis vom 23. November 2026

P08–P10 sind in Version 1.0.3 abgeschlossen. [M4_NACHWEIS](M4_NACHWEIS.md) dokumentiert die 58 Core-Tests, erfolgreichen Windows-Build, 91 grafischen Einzelprüfungen, elf kontrollierten Renderbilder und nativen Eingabeschritte. TEST-003/004 prüfen konkurrierende Reservierungen, Teilmengen, volle Lager, Abbruch und Verlust; der P08/P09-Anteil von TEST-005 prüft bewegte Ziele und Hintergrundsimulation. Die regulär finanzierte Kette bis Außenposten, Kristallimport, Elektronik und Sensorschiff erweitert TEST-006. TEST-011 und TEST-020 erhalten Raumaufklärung und militärisch-wirtschaftliche Save/Load-Fortsetzung einschließlich V3-Migration. Reale Konvoikämpfe aus P11, KI und vollständige Partie bleiben offen.

## Ausgeführter M3 Nachweis vom 23. November 2026

P06/P07 sind in Version 1.0.2 geprüft. Der vollständige Aufbau, die realen Befehle, Testbestände, Ergebniszuordnung und Grenzen stehen in [M3_NACHWEIS](M3_NACHWEIS.md). 43 Core-Tests (15 neue M3-Fälle), Windows-Build und 71 grafische Einzelprüfungen sind bestanden; sieben Renderbilder wurden kontrolliert. Tatsächliche Maus-/Tastatureingaben bestätigen Gefecht auf zwei Wegen, Reserve/Rückzug, Auswahlrahmen und Gruppen sowie eine Stellung mit zwei Verteidigungslinien und unterbrochenem Nachschub. TEST-007 und der P06-Anteil von TEST-011 sind damit nachgewiesen; militärische Speicherung erweitert den aktuellen Umfang von TEST-020. Reguläre Träger und vollständige Invasionen bleiben den späteren Szenarien vorbehalten.

## Zuordnung zusätzlicher Fachtests

Die detaillierten Beispiele `AI-T01` bis `AI-T05`, `DIP-T01` bis `DIP-T05`, `WIN-T01` bis `WIN-T04` und `SYS-T01` in [AI_DIPLOMACY](AI_DIPLOMACY.md) ergänzen diese Szenarien. Sie dürfen dieselben ausführbaren Fixtures verwenden. Die Anforderungs-IDs bleiben die fachliche Referenz; Testnamen werden bei der Enginewahl auf das tatsächliche Testwerkzeug abgebildet.

## Ausgeführter M1/M2-Kernnachweis vom 23. November 2026

Produktversion **1.0.1**, Unity **6000.3.29f1**, Speicherformat **2**. `powershell -ExecutionPolicy Bypass -File tools/Test-Core.ps1` führt die unabhängigen C#-Verhaltenstests aus. Der Lauf in `TestResults/Core/results.txt` meldet **28 bestandene Tests**. Die Implementierung und ausführbaren Prüfungen stehen in `Assets/PlanetOne/Core` und `Tests/Core/CoreTests.cs`; das erzeugte Ergebnisprotokoll wird nicht als Quellcode eingecheckt.

| Paket / Szenariobezug | Tatsächlich geprüfter Teilumfang |
|---|---|
| P02–P03 / TEST-001, ARCH-001, ARCH-008–010 | Feste Schritte bei unterschiedlicher Bildratenaufteilung; Pause mit vorgemerkten Befehlen; gleicher Wirtschaftsablauf bei 0,25×, 0,5× und 2×; gemeinsame Hintergrundsimulation; Berechtigungen, Duplikatschutz und strukturierte Rückmeldungen; gespeicherte Fraktionen und Peace/War-Szenariobeziehung. |
| P04 / SURFACE-005–007 | Bauplatz und Erreichbarkeit, physische Materialanlieferung, konkurrierende Reservierungen und zwei priorisierte Bauplätze. Straßenunterbrechung hält geladene Fracht an; Reparatur und Umweg setzen sie ohne Positionssprung fort. Bauabbruch vor/nach Beladung und Abriss erhalten die ausgewiesenen Mengen. Vier Rückfrachten an eine ansonsten volle Quelle kommen wieder frei. |
| P05 / TEST-002 und Wirtschaftsanteil TEST-006, ECO-002–007 | Erz-/Metall-/Bauteilproduktion, Nutzung ungebundener lokaler Vorräte, Unterbrechung ohne doppelten Rezeptverbrauch, Energie-/Arbeitskräftemangel und Prioritäten, Nahrungsmangel und reguläre Erholung sowie der unten beschriebene Langlauf. |
| P03, P04, P05 / aktueller Teil von TEST-020, ARCH-014 | Save/Load mit laufender Fracht, vorgemerkter Straßenreparatur, Rückfracht und Reservierungen; identische Fortsetzung; Ablehnung ungültiger Zustände. Migration sowohl einer gezielten Format-1-Fixture als auch eines unveränderten Originalspielstands aus dem ersten Prototyp. |
| Vorgezogener P08-Anteil / SPACE-002 | Der Mond bleibt relativ zu seinem bewegten Bezugsplaneten; dieser Test ist kein Nachweis von Schiffen oder Kolonisierung. |

### Reproduzierbarer Wirtschaftslanglauf

`SustainableColony` verwendet Seed **2026** und die bestehende Karte mit zwei Kolonien und einem neutralen Mond. Aster startet in dieser ausdrücklich definierten Fixture mit **16 Bewohnern, 60 Nahrung, 100 Metall und 20 Bauteilen**; alle anderen Güter sind null. Der Standardstart besitzt 40 Bauteile, die Fixture reduziert diesen Vorrat vor Beginn, damit der Ausbau den Eigenproduktionsnachweis auch für Bauteile erbringen muss. Nach dem Start werden keine Bestände injiziert; interplanetare Importe existieren in diesem Umfang nicht.

1. Auf Aster werden Solaranlage `(10,5)`, Hydroponik `(9,7)`, Mine `(4,4)`, Schmelze `(6,5)`, Werkstatt `(11,5)` und Wohnhabitat `(7,7)` über normale Bauaufträge bestellt. Auf Nereid entstehen Hydroponik `(9,7)` und Solaranlage `(10,5)` aus dessen eigenen Startvorräten. Koordinaten sind nullbasiert; die Straßen stammen aus der regulären Startkarte.
2. Nach **180 Simulationssekunden Aufbau** müssen alle angeforderten Aster-Gebäude fertig sein. Anschließend laufen **24.000 weitere Schritte à 0,05 Sekunden**, also volle **20 Simulationsminuten**. Jeder Schritt verlangt `FoodShortageSeconds == 0` und Produktivität 1; alle 1.000 Schritte wird die Speicherzustandsintegrität geprüft.
3. Danach werden vier Lager auf `(12,5)` bis `(15,5)` gebaut und für ihre Fertigstellung weitere 90 Simulationssekunden eingeräumt. Die abgeschlossenen Gebäude kosten insgesamt **116 Metall und 26 Bauteile** und übersteigen beide Startvorräte. Für alle sechs Güter wird der tatsächliche Bestand einschließlich geladener Fracht gegen Startbestand plus Produktion/Rückgewinnung minus Verbrauch abgeglichen.

Der erfolgreiche Lauf endet mit **28 Bewohnern und 21 Arbeitskräften**, **360 erzeugter und 311 verbrauchter Nahrung** sowie vier fertigen Erweiterungslagern. Diese Endwerte umfassen Aufbau, 20-Minuten-Phase und anschließenden Ausbau. Anfangsnahrung wurde damit nachweislich durch eigene Produktion ersetzt. Endliche Erzvorkommen bleiben endlich; der Test behauptet keine zeitlich unbegrenzte Selbstversorgung.

Störungen werden getrennt in ausgewiesenen Fixtures geprüft: Nahrungsknappheit ohne kostenlose Erholungsrationen, Energie-/Arbeitskräftemangel, Straßensperre und Umweg, Bauabbruch, Abriss sowie Rückfracht bei vollem Quelllager. Diese Fixtures sind keine zusätzlichen Ressourcenquellen im normalen Spiel.

### Getrennter Build- und Grafiknachweis

`tools/Unity.ps1 -Action Build` hat den Windows-Player in Produktversion **1.0.1** erfolgreich mit Exitcode 0 erzeugt. `tools/Test-Prototype.ps1 -Visible` hat anschließend **58 programmatische Prüfbedingungen** bestanden und vier Renderbilder für Sonnensystem, Oberfläche, Gebäudedetails und wiederhergestellte Oberfläche gespeichert. Belegordner: `TestResults/Smoke/20261123-172324`. Alle vier Bilder wurden visuell geprüft; die Produktversion ist im Player lesbar.

**Die vollständige manuelle Mausbedienungsprüfung der erweiterten Wirtschaft ist weiterhin offen**; beim aktuellen Prüflauf stand der native Computer-Use-Zugriff nicht zur Verfügung. T-006 in [DECISIONS](DECISIONS.md) legt deshalb für M1/M2 die technische Abnahme über normale Controller-Bedienpfade im sichtbaren Player und visuelle Bildkontrolle fest. Damit wird kein physischer Maustest als bestanden behauptet; dieser bleibt eine zusätzliche Praxisprüfung spätestens für M8. Forschung, Gefechte, KI, Diplomatie und die vollständigen späteren Szenarien bleiben ungeprüft.

## Lokaler M7-Nachweis vom 24. November 2026

P16–P18 sind in Version 1.0.8 lokal implementiert. Tests/Core/DiplomacyTests.cs ergänzt 30 Verhaltensszenarien (insgesamt 126 Core-Tests) für TEST-014 bis TEST-019 und den M7-Anteil von TEST-020: Rechte/Zustimmungen/Krieg, physischer Handel und Verlust, Koalitionssicht, exklusive Beiträge, reale gemeinsame Invasion mit festgelegtem Eigentümer, Räumungsfrist, bezahlter Torbau, friedlicher/gemeinsamer/gleichzeitiger Sieg, Änderungen im letzten Tick, Wiederaufbau und einmaliges Ausscheiden. KI-KI-Verhandlung sowie tatsächliche Handels-/Eskortausführung und begründete Kündigung sind unabhängig von Spielerbefehlen geprüft. Der unveränderte V5-Spielstand und M7-Save/Load-Fortsetzung bleiben Regressionen. Windows-Build und 131 fensterlose Player-Prüfungen bestehen; 18 Weltbilder werden erzeugt. [M7_NACHWEIS](M7_NACHWEIS.md) nennt Bestände, Zeitfenster und Grenzen. IMGUI/manuelle Bedienung und M8-Gesamtszenario sind ausdrücklich nicht dadurch abgenommen.

## TEST-040: Zweispuriger Verkehr und zielgebundene Befehlsanzeige

Bezug: LOG-015, SURFACE-011, GUI-022, D-045–047.

- Gegenläufige Transporter erreichen auf getrennten Richtungsfahrspuren ihre Depots ohne kooperatives Ausweichen; Körper und Bewegungssegmente überlagern sich nie.
- Mehrere echte Materiallieferungen und Baufahrzeuge passieren Verzweigungen, schließen bezahlte Baustellen ab und erhalten alle Ressourcen. Gegenverkehr gilt auch an getrennten Depotzugängen; Rückfahrt, Straßenreparatur und Save/Load erhalten die tatsächlichen Positionen.
- Zwei Panzer erreichen benachbarte Hexfelder. Ein stehender Panzer bleibt bei freier Umfahrung unverändert, auch wenn ein Hindernis während einer bereits begonnenen Bewegung auftaucht. Eingeschlossene Einheiten dürfen weiterhin tatsächlich nötige Hilfe anfordern.
- Beim Ausfahren aus dem Mauerring zu einem Ziel hinter der gegenüberliegenden Mauer führt schon der erste Fahrschritt auf die Torroute. Mehrere Panzer passieren das Tor mit Fahrzeugabstand und erreichen ihre einzeln reservierten Felder. Bei vollständig geschlossenem Ring warten sie. Ein geänderter Fahrbefehl verwirft die alte Zielzuordnung.
- Ein arbeitendes Baufahrzeug behält Identität und Arbeitsposition, während ein Panzer einen freien Umweg nimmt. Erst Abschluss oder Abbruch erlaubt die Rückfahrt.
- Im isolierten Player erscheinen grüne bzw. rote Bögen aus tatsächlichen Mausbefehlen. Sie verschwinden nach realer Ankunft oder einem tatsächlichen Schuss. Bildkontrolle und aktive Anzeigenelemente werden getrennt geprüft; kein Screenreader, Computer-Use oder Arbeitsdesktopwechsel.

Aktuelle Laufdaten und verbleibende Integrationsprüfungen stehen in [GUI_BEWEGUNG_BAU_NACHWEIS](GUI_BEWEGUNG_BAU_NACHWEIS.md).

**Ergänzung TEST-040:** Auf der früheren Fahrbahnbreite müssen entgegengesetzte Kuriere gleichzeitig starten und auf gerader sowie gekrümmter Strecke ohne Ausweichen ankommen. Tatsächliche Modellhüllen einschließlich Drehung und Kran müssen in ihre Spur passen; eine Nahaufnahme zeigt beide Modelle nebeneinander. Luftfracht behält ihre bisherige Größe.

## TEST-041 Versorgungsnetz ohne permanente Asphaltflächen

- Grundlage: LOG-016, D-048, T-075–077, P04/P05/P19/P20.
- Start-/Zielverbindung um Fels und Gebäude planen; vollständige Vorschau und atomare Ausführung müssen denselben Pfad prüfen. Eigentumswechsel, fremde Quelle, ungültiges Ziel, unpassierbare Barriere und Gaswelt ablehnen, ohne Teilstrecken anzulegen.
- Freier Endpunkt bleibt bebaubar. Material und Baufahrzeug fahren tatsächlich zum bezahlten Bau; keine Waren werden durch Planung erzeugt. Gequeue-te Verbindung speichern/laden und exakt fortsetzen.
- Normale Ansicht enthält keine Asphaltmeshes; Logistikansicht und Auswahl verändern keine Simulation. L, sichtbarer Schalter, zwei Endpunkte, ungültiges Ziel, Esc und Ansichtswechsel prüfen. Aktive Lieferungen und Vorschau im wirklichen Player aufnehmen.
- Große Fahrzeugmodelle samt Dreh-/Kran-/Hanghülle bleiben getrennt; echte geladene und leere Rückfahrten unterscheiden sich. Früherer TEST-040 zur schmalen sichtbaren Fahrbahn ist durch dieses Konzept ersetzt, die Gegenverkehrs-/Kollisionsprüfungen bleiben bestehen.

## TEST-042: Verbindungen, Angriffsanfahrt und Befestigungen

- Schmale Straßen zeigen das geplante Netz dauerhaft; größere Modelle und Gegenverkehr bleiben erhalten, Gaswelten bleiben ohne Straßen.
- Ein sichtbarer, feindlicher Gegner außerhalb der Waffenreichweite wird durch tatsächliche Anfahrt in Reichweite bekämpft. Auch wenn seine unmittelbaren Nachbarfelder unerreichbar sind, genügt eine erreichbare Schussposition. Keine Schüsse außerhalb der Reichweite oder ohne die erforderliche Schusslinie.
- Der rote Zielbogen bleibt während der Anfahrt bestehen und verschwindet beim tatsächlichen Schuss. Beide Bogenfarben sind transparenter und nur für ausgewählte Akteure sichtbar; Abwahl löscht keine Befehle, Wiederwahl zeigt aktive Bögen wieder.
- Ein sechsteiliger Mauerring mit Tor verbindet seine Nachbarn. Entfernen eines Segments aktualisiert die Anschlüsse; die Bauvorschau zeigt die benachbarten Anschlüsse. Mauern sind schmal und besitzen kein breites Gebäudefundament.

- Freie Fahrt über mehrere Waben bleibt auf einer geraden Weltstrecke bei unveränderter Geschwindigkeit. Hindernisse erfordern weiter einen befahrbaren Korridor. Bei Zielwechsel/Halt wird die aktuelle Wabenmitte ohne Teleportation erreicht; Save/Load setzt denselben Verlauf fort.
- Linksklick auf Landschaft hebt Einheitenauswahl und sichtbare Bögen auf, ohne einen Haltbefehl zu erfinden; Auswahl eines anderen Objekts wechselt die Markierung.
## TEST-043 · Freie Kolonielogistik bis zum Spielende

**Grundlage** M10/P23, LOG-018 und F05. Ohne vorgebaute Straße einen erreichbaren Bauplatz beauftragen. Verladung, sichtbaren Kurier, Nutzungsspur und Fertigstellung beobachten. Eine durch unpassierbares Gelände abgetrennte Quelle darf keinen Bau finanzieren. Nach Wiederherstellung der Verbindung wird der tatsächliche Bestand genau einmal verbraucht. Bei Save/Load müssen Reservierungen, Fracht und Nutzungsspuren erhalten bleiben. In beiden regulären F05-Verläufen müssen die Ressourcenbilanzen bis zum Einzel- bzw. Koalitionssieg aufgehen. Bei Gaswelten dürfen Lieferungen keine Bodenspuren erzeugen.
## TEST-044 · Wasserstoff vom Gasband zum Zielhafen

**M11/P24, ECO-009.** Auf einem kolonisierten Gasriesen Solaranlage, Gasförderer, Lager und Raumhafen regulär bauen. Während eines beladenen Drohnenflugs speichern, laden und bis zur Ankunft fortsetzen. Verglichen werden der vollständige Spielzustand, die Lagerbestände, die geförderte Menge und der verbleibende Gasvorrat. Bei acht Wasserstoff im Hafen und einer Exportreserve von drei muss eine Bestellung über acht genau fünf an den zweiten Hafen liefern. Einen vollen Stationsspeicher, die letzte förderbare Charge, erschöpftes Gas und einen abgelehnten Bodenbauplatz getrennt prüfen. Im Windows-Player schwebende Station und gelieferten Hafenbestand kontrollieren.

## TEST-045 · Fahrzeuge, Figuren und Betriebsanimationen

Zwei Kuriere an derselben Ausfahrt losschicken. Nach der ersten Ausfahrt speichern und laden und den Abstand beim zweiten Start prüfen. Im Windows-Player den Abstand beider Modelle im Konvoi und bei Gegenverkehr beobachten. An einem Panzer die vier Aufstandspunkte gegen das tatsächliche Gelände prüfen. Eine Fußtruppe durch ein eigenes Tor bewegen und Bewegung von Hüfte und Knie sowie Öffnen und Schließen der Schranke verfolgen. Eine Leerfahrt muss beide Ladeschleusen betätigen. Das Fahnentuch bewegt sich an der freien Kante, seine Mastkante bleibt fest. Beobachtete Schüsse und Zerstörungen erzeugen Partikel auch im ersten sichtbaren Bild. Der Düsenstrahl eines fliegenden Aufklärers folgt seinen Triebwerken.

## TEST-046 · Heimatfahrzeuge, Instandsetzung und Befestigungen

Drei Lieferungen gleichzeitig an ein Lager bestellen. Eine fährt, zwei warten reserviert. Während der Entladung im Lager eine Weiterlieferung zu einem dritten Gebäude bestellen. Der erste Wagen muss zum eigenen Parkplatz zurückkehren. Ein geparkter Wagen übernimmt den neuen Auftrag. Bei einer Abholung aus einer Produktion fährt er zuerst leer vom Depot zur Quelle. Beide Ladungen müssen vollständig ankommen. Beim Rückbau Material und Fahrzeuge am Depot zählen. Ein leerer Rückbautransporter darf die ehemalige Abholstelle nicht erneut anfahren. Am Bauplatz während des Entladens beobachten, wie der Behälter vom weiter sichtbaren Fahrzeug heruntergehoben wird.

Einen Panzer quer an einem sichtbaren Gegner vorbeifahren lassen. Marschziel, verbrauchte Munition, Ausrichtung und Rückstoß prüfen. Dieselbe Rückstoßkontrolle am Geschützturm durchführen. Bei kritischer Beschädigung Rauch und Feuer, nach der Fahrt zwei verblassende Kettenspuren prüfen. Eine mobile Werkstatt mit begrenztem Teilevorrat abstellen und die reparierten Strukturpunkte gegen die verbrauchten Teile rechnen.

Vier Fußtruppen auf dasselbe Feld schicken und ihre tatsächlichen Endpositionen vergleichen. Ein Tor aus allen sechs Richtungen prüfen. Eine geschlossene Mauer auf unebenem Gelände mit einem Geschützturm ergänzen. Die Auswahl aus verschiedenen Richtungen und in allen drei Oberflächenlayouts testen.

Alle vier Bodengeschütztürme zwischen zwei Mauersegmente setzen. Beim vollen Schwenk müssen Drehteller, Waffenwiege und Rohre oberhalb beider Mauerkronen bleiben. Auf der Prüfkarte darf der Abstand zwischen Maueranschluss und Drehteller höchstens 0,12 Welteinheiten betragen. Einen ausgewählten Panzer um ein geparktes Fahrzeug fahren lassen und in der Kurve speichern. Beim Laden müssen Kurve und Ziel erhalten bleiben. Im Player die innere und äußere Kettenspur sowie die Position des Energiebalkens zwischen zwei Simulationsticks prüfen.

**Ergänzung TEST-046.** Kaserne und Fahrzeugwerk jeweils einen Auftrag fertigstellen lassen. Das Modell muss durch das geöffnete Tor treten oder fahren, danach schließt das Tor. Mit der mobilen Werkstatt über ein beschädigtes Fahrzeug und Gebäude fahren und den Schraubenschlüssel prüfen. Bei gemischter Auswahl den Bewegungszeiger prüfen. Zwei benachbarte beschädigte Fahrzeuge und ein drittes in zwei Waben Entfernung bereitstellen. Die Werkstatt arbeitet die beiden Nachbarn nacheinander ab. Ein beschädigtes Fahrzeug per Rechtsklick zur stationären Werkstatt schicken. Während der Arbeit speichern und laden und Teileverbrauch, Gesundheit und Ausfahrt vergleichen.

**Ergänzung TEST-038 · Flug und Raumauswahl.** Eine Flotte rückwärts mit der Maus einrahmen, anschließend ein bewegtes Schiff einzeln anklicken. F3 zweimal betätigen und die Namen im Flug beobachten. Ein Schiff quer am Stern vorbeischicken, den prognostizierten Kurs mit den späteren Positionen vergleichen und während eines Wendemanövers speichern. Ein ruhendes Schiff in einem Nahorbit muss nach Laden dieselbe Relativposition behalten. Schiffe in verschiedener Entfernung zur Sternmitte für dieselbe Zeit Strahlung aussetzen und die Hüllenschäden vergleichen. Ein direkt auf den Stern gerichteter Anflug muss außerhalb der Gefahrenzone enden.

## TEST-047 · Beladener Sprung und Rückflug

1. „Sprungverbindung Helia–Vesper“ zweimal mit demselben Startwert beginnen und die Bahnen vergleichen. Ein anderer Startwert muss die Ausgangslage verändern.
2. Auf Aster einen Frachter mit 12 Metall losschicken. Die Startrampe reserviert genau 12 freie Einheiten. Beim Raketenstart verlassen sie das Hafenlager, bei der Übergabe erreichen sie das Sprungschiff. Ein zweiter Befehl für denselben Frachter darf weder ein zweites Schiff noch eine weitere Abbuchung erzeugen. Fremdes Schiff, reservierte Ware, fehlender Frachtraum und abgeschaltetes Zieltor müssen den Start verhindern.
3. Während der Reise nach Vesper umschalten und dort speichern. Das Schiff erscheint nur im Transitmanifest. Nach Laden müssen beide Systemuhren, beide Kolonien und die Fracht erhalten sein. Vor dem 240. Tick darf das Schiff im Zielorbit noch nicht sichtbar sein.
4. Im freien Zielorbit Kennung, Besitzer, Besatzung und Ladung mit dem Abflug vergleichen. Die 12 Metall am Hafen von Lumen entladen lassen und mit demselben Schiff zurückkehren. Die beiden bisherigen F05-Siegpfade zusätzlich durchspielen.

Die automatisierten Core-Prüfungen laufen mit `tools/Test-Core.ps1`. Für den Windows-Nachweis zuerst `tools/Unity.ps1 -Action Build`, dann `tools/Test-Presentation.ps1 -SessionUiOnly` ausführen. Die Bilder `m12-departure.png`, `m12-transit.png` und `m12-arrival.png` liegen im jeweiligen Prüflauf unter `TestResults/Presentation`.

## TEST-048 · Schiffbau aus der Systemansicht

In allen drei Layouts Schiffbau öffnen. Einen eigenen Raumhafen wählen und zivile Vorschauen, Rohstoffsymbole und Forschungssperren prüfen. Eine eigene Orbitalwerft auf der Karte anklicken, zweimal eine Korvette bestellen und den ansteigenden Fortschrittsbalken sowie die Auftragszahl prüfen. Rechtsklick entfernt zuerst den letzten wartenden Auftrag desselben Typs. Wird der laufende Auftrag storniert, kehren bereits bezahlte Waren und Besatzung bei ausreichendem Lagerplatz zurück. Während eines Auftrags speichern, laden und bis zur nächsten Ausgabe fortsetzen. Beim Verlust des Hafenanschlusses den wartenden Zustand überprüfen.

## TEST-049 · Konkurrierende Wrackbergung

1. Einen beladenen Frachter im eigenen Sensorbereich verlieren. Zwei Bergungsschiffe gleichzeitig je 24 Kristalle aus einem Wrack mit 30 Kristallen bergen lassen. Die Aufträge müssen 24 und 6 Kristalle sowie die zugehörigen Hafenplätze reservieren. Während der Aufnahme speichern und laden. Beide Läufe müssen dieselben 30 Kristalle am Ziel und identische Endzustände ergeben.
2. Bei drei freien Lagerplätzen höchstens drei Einheiten reservieren. Vor der Aufnahme abbrechen und die erneute Verfügbarkeit prüfen. Nach der Aufnahme den Zielhafen verlieren oder das beladene Bergungsschiff zerstören. Die Ladung muss am Ersatzhafen eintreffen oder genau einmal am neuen Verlustort liegen. Verluste leerer Schiffe und Verluste in der Korona erzeugen keine bergbaren Waren.
3. Der KI ein sichtbares und ein unbekanntes Wrack anbieten. Sie muss den Schiffbau bezahlen und über dieselbe Befehlsschnittstelle die sichtbare Ladung physisch abholen und am Hafen entladen.
4. Im Windows-Player das fertige Bergungsschiff auswählen, das Wrack im Reiter **Flotte → Bergung** ansehen und eine Ware für einen eigenen Hafen beauftragen. Im Schiff und am Hafen den tatsächlichen Übergang prüfen.

Reproduzierbar mit `tools/Test-Core.ps1`, `tools/Unity.ps1 -Action Build` und `tools/Test-Presentation.ps1 -BuildSidebarOnly`. Der isolierte Playerlauf legt `salvage-wreck-and-port.png` unter `TestResults/Presentation` ab. In Version 1.0.32 bestanden 248 Core-Prüfungen. Der gebaute Windows-Player fertigte das Bergungsschiff, zeigte das geortete Wrack und lieferte 12 Nahrung an den Hafen von Aster.

## TEST-050 · Fracht zwischen Startrampe und Orbit

1. Einer Orbitalwerft einen Korvettenbau erteilen. Bei ausreichendem Bestand enthält die erste gemischte Rakete vier Nahrung und 20 Metall. Während der Verladung ist die Ware reserviert, im Flug befindet sie sich in der Rakete. Erst nach der Ankunft kann die Werft sie verwenden.
2. Während des Aufstiegs speichern und laden. Endbestand, Rücknahmeplatz und Bauzustand beider Läufe müssen übereinstimmen. Zwei manuelle Ladeaufträge an derselben Rampe nacheinander abfertigen. Einen beladenen Aufstieg abbrechen und den Rückflug bis zur tatsächlichen Lagergutschrift verfolgen.
3. Neun Kristalle vom Orbit herablassen. Während des Sinkflugs zwischen System und Kolonie wechseln. Am Boden müssen Landung und Entladung sichtbar sein. Wird das Mutterschiff zuvor zerstört, muss der abgekoppelte Lander seine Ware trotzdem genau einmal abliefern.
4. Eine Zuladung für den Systemsprung bestellen. Durch das Tor fliegt das Schiff nach der Raketenübergabe. Die zwölf Sekunden Sprungzeit beginnen mit dem tatsächlichen Abflug.

Die Waren- und Speicherprüfungen laufen mit `tools/Test-Core.ps1`. Nach `tools/Unity.ps1 -Action Build` erzeugt `tools/Test-Presentation.ps1 -CargoRocketOnly` Bilder vom Beladen bis zum Entladen in `TestResults/Presentation`. Die Sprungbedienung im Player prüft `tools/Test-Presentation.ps1 -SessionUiOnly`. In 1.0.33 bestanden 252 Core-Prüfungen. Im gebauten Windows-Player waren dieselbe Werftladung beim Start und beim Orbitalanflug sowie die Entladung eines Landers mit neun Kristallen auf Aster sichtbar.

Für den hohen Aufstieg im Flug **Flug ansehen** wählen. Über zwölf Geländeeinheiten Höhe müssen die Rakete und ihr zurückbleibender Kondensstreifen im Kamerabild liegen. Die Aufnahme `rocket-02-high-ascent.png` zeigt diesen Abschnitt.

## TEST-051 · Kampagne und Sonderszenario

1. Ein frisches Profil öffnen. Kapitel 1 und die Havarie sind spielbar. Eine direkte Anforderung des zweiten Kapitels muss abgewiesen werden.
2. In Kapitel 1 eine Hydroponik auf der Erde bauen. Während des Baus speichern und laden. Erst zwölf produzierte Nahrung schließen den Auftrag ab. Aus dem Ergebnisfenster zu Kapitel 2 wechseln.
3. Zwölf Kristalle von Aster nach Lumen springen lassen. Im Flug aus der Zielansicht speichern und fortsetzen. Der Sieg erscheint nach der physischen Entladung am Hafen. Einen älteren Spielstand laden und das Profil erneut öffnen. Die Freischaltung bleibt bestehen.
4. Die Havarie separat sowohl durch echte Bergung abschließen als auch durch Zeitablauf verlieren. Ein Neustart stellt Schiff, Wrackladung und die volle Missionszeit wieder her.

Die Regeln laufen mit `tools/Test-Core.ps1`. Nach `tools/Unity.ps1 -Action Build` spielt `tools/Test-Presentation.ps1 -CampaignOnly` beide Kapitel im isolierten Windows-Player und prüft das Ende und den Neustart des Sonderszenarios. `tools/Test-Presentation.ps1 -SupplyNetworkOnly` verfolgt die Baustellenlieferung und die leere Rückfahrt zum Parkplatz.

In Version 1.0.34 bestanden 256 Kernprüfungen einschließlich der beiden F05-Siegpfade. Der Windows-Player durchlief beide Kapitel, lud den ersten Auftrag während des Baus, zeigte die Fristniederlage und behielt die Freischaltung nach dem erneuten Öffnen des Testprofils.

## TEST-052 · Geschlossene Planetenkarte und Kolonieausdehnung

1. Im Kernlauf die sechs Nachbarkanten an beiden Kartenübergängen verfolgen. Die in fünf Schritten erreichbare Menge muss dort mit der Bauprüfung übereinstimmen. Auf einem Bauplatz fünf Schritte vom Kontrollzentrum ist ein Auftrag möglich. Bei sechs Schritten muss auch die Befehlsverarbeitung ablehnen. Beim Rückbau des letzten Ankergebäudes zwischen Vorschau und Ausführung darf kein Material reserviert werden.
2. Einen Panzer, beladene Kuriere und ein Baufahrzeug über beide Arten von Kartenübergängen schicken. Fahrt, Lieferung, Fertigstellung und die Fortsetzung einer gespeicherten Fahrt müssen gelingen.
3. Im privaten Testdesktop mit **tools/Test-Presentation.ps1 -SurfaceEdgeOnly** Kolonie, Ozeanwelt und Gasriesen herauszoomen. Eine Wabe auf der anderen Halbkugel ansteuern und wieder in die Detailansicht wechseln. Dieselbe Zelle muss unter der Bildschirmmitte liegen. Die Übersicht zeigt aktuell aufgeklärte Kontakte und einen typgerechten Atmosphärensaum.
4. Bei jedem Planetentyp die sechs Eckpunkte jeder Wabe jenseits von 60° Nord und Süd auf ihre lokale Tangentialebene projizieren. Das Verhältnis der beiden Hauptachsen muss unter 1,10 liegen. Eine polnahe Wabe im Player direkt per Kamera-Strahl auswählen.

Der Windows-Player hat 840 Polwaben auf sechs Welten geprüft. Die höchsten Achsenverhältnisse waren 1,063 auf Aster, 1,066 auf Nereid und Sahra, 1,060 auf Khepri und Zephyr sowie 1,068 auf Pelagia. Im Vergleichsentwurf mit Breitenkreisen erreichte Aster 13,8 und Zephyr 25,8. Gemessen wird in der lokalen Tangentialebene. Am sichtbaren Planetenrand verkürzt die Kameraperspektive die Waben zusätzlich. [Polansicht aus dem Windows-Player](PLANETENPOLE_1_0_35.png)

Version 1.0.35 bestand 259 Core-Prüfungen mit **tools/Test-Core.ps1**. Nach dem Windows-Build mit **tools/Unity.ps1 -Action Build** bestand der Player 25 Prüfungen im Pol- und Kameralauf sowie 1.232 Prüfungen im vollständigen Lauf mit **tools/Test-Presentation.ps1 -ReferenceSave TestResults/Reference/victory.json**. Beide Player-Läufe verwendeten einen privaten Windows-Desktop.

## TEST-053 · Durchgehendes Kugelterrain und Sensornebel

1. Im Windows-Player mit `tools/Test-Presentation.ps1 -SurfaceEdgeOnly` Kolonie, Ozeanwelt und Gasriesen öffnen und sieben Zoomstufen von 3 bis 24 durchfahren. Derselbe Geländekollider und die vorhandenen Koloniemodelle müssen aktiv bleiben.
2. In der Gesamtansicht auf das sichtbare Kontrollzentrum klicken. Das Spiel muss genau dieses Gebäude bei unverändertem Zoom auswählen. Auf der anderen Halbkugel und in Polnähe müssen sich Waben unter der Kameramitte treffen lassen.
3. An einer beobachteten Grenze zwischen zwei Sensorzellen die gezeichnete Maske prüfen. Die Zentren sollen vollständig hell und dunkel sein, auf der gemeinsamen Kante muss ein Zwischenwert liegen. Die Bildkontrolle umfasst Gelände, Wabenrand, Koloniemodelle und Atmosphärensaum.

In Version 1.0.36 bestanden 259 Kernprüfungen, 54 Einzelprüfungen im Oberflächenlauf, 355 im Interaktionslauf und 1.231 im vollständigen Player-Lauf mit Referenzpartie. Die gemessene Framezeit der Kolonie lag im 95. Perzentil bei 16,65 ms. Die Player-Prüfungen liefen auf einem separaten Windows-Desktop. [Kolonie und Sensornebel aus dem Windows-Player](PLANETENOBERFLAECHE_1_0_36.png)

## TEST-054 · Modellform, Biome und Globusnavigation

1. Im Oberflächenlauf stehen Lagerhäuser an beiden Kartenecken und am Pol. An jedem Standort die Matrizen der gezeichneten Bauteile und der Bauvorschau auslesen. Alle Achsen müssen ihre Länge und rechten Winkel behalten. Vorschau und fertiges Fundament müssen denselben Punkt treffen.
2. Bei Zoom 4 und 24 mit der rechten Maustaste einen Geländepunkt abseits der Bildschirmmitte greifen. In beide Richtungen und zum Ursprung ziehen. Nach dem Einschwingen bei gehaltenem Zeiger muss der physische Trefferpunkt bei jedem Schritt weniger als 0,65 Bildpunkte vom Zeiger abweichen. Auf dem Gasriesen denselben Versuch mit der sichtbaren Wolkendecke durchführen.
3. Im privaten Testdesktop alle sechs Landschaften aufnehmen. Bewuchs, Eishindernisse, geschichtete Schluchten, Felsgruppen, Inselküsten und Wolkenbänder prüfen. Im Kernlauf die Landflächen der geschlossenen Ozeanwelt über ihre Nachbarfelder verfolgen. Mindestens fünf voneinander getrennte Inseln müssen je acht oder mehr Landwaben enthalten.

Im Windows-Player 1.0.37 wich der gegriffene Punkt auf dem festen Gelände bei allen sechs Ziehversuchen höchstens 0,008 Pixel vom Mauszeiger ab. Auch nach einem langen Zug über den sichtbaren Kugelrand und zurück lag dieselbe Geländestelle wieder unter dem Zeiger. Die Prüfläufe mit `tools/Test-Core.ps1` und `tools/Test-Presentation.ps1 -SurfaceEdgeOnly` bestanden 260 Kernprüfungen und 104 Prüfungen im Windows-Player. Die vier Geschützturmtypen drehten bei der Messung am Kugelgelände frei über der Mauerkrone. [Sechs Planetenlandschaften aus dem Windows-Player](PLANETENLANDSCHAFTEN_1_0_37.jpg)

## TEST-055 · Geografie an den Kartenübergängen

1. Im Kernlauf für zwei Startwerte die umlaufende Karte und beide gefalteten Ränder aller Planeten abtasten. Unterschiedliche Kartenkoordinaten desselben Ortes müssen dieselbe Kugelposition, Höhe und Geländeklasse ergeben. Eine Inselküste muss den umlaufenden Kartenübergang schneiden.
2. Mit `tools/Test-Presentation.ps1 -SurfaceEdgeOnly` im Windows-Player die gegenüberliegenden Waben über ihre Simulationsnachbarschaft finden. Beide Endpunkte und die Mitte jeder Randkante geometrisch zuordnen. Position, Beleuchtungsnormale, Höhe und Hangneigung beziehungsweise Wassertiefe vergleichen. Die Höhe entlang der Übergänge muss auch auf der Naht variieren.
3. Asters Kartenrand bei gleichem Blickwinkel mit dem vorherigen Player vergleichen. Für Wald, Wüste, Eis, Fels, Ozean und Gas zusätzlich die Landschaftsansichten kontrollieren. [Bildvergleich aus dem Windows-Player](GELAENDEUEBERGANG_1_0_38.jpg)

Version 1.0.38 bestand 261 Kernprüfungen und 117 Prüfungen im Oberflächenlauf. In 2.816 gerichteten Kantenvergleichen auf sechs Planetentypen einschließlich Wasser- und Wolkenflächen betrug der größte Unterschied bei Position, Normale und Materialwerten jeweils null. Auf Aster überdecken die Stichproben am Übergang 1,91 Höheneinheiten.

## TEST-056 · Bodenverkehr und Gebäudezufahrten

1. Mit `tools/Test-Core.ps1` zwei befahrbare Korridore mit gleich vielen Waben vergleichen. Die Versorgung wählt die geringere Summe der Kugelbögen. Gefaltete und umlaufende Kanten in beiden Richtungen zwischen zwei Ticks abtasten. Transporter, Baufahrzeug und Panzer müssen die Naht passieren und nach dem Laden ihr Ziel erreichen.
2. Mit `tools/Test-Presentation.ps1 -SupplyNetworkOnly` eine tatsächliche Materiallieferung bis zum Bau beobachten. Die erste Lieferung hält an der sichtbaren Annahmepalette. Beim Entladen bewegt sich der Behälter. Die anschließende Leerfahrt beginnt am Haltepunkt. Der Kran fährt zum Gerüst und arbeitet dort bis zur Fertigstellung.
3. Mit `tools/Test-Presentation.ps1 -SurfaceEdgeOnly` an drei Lagerstandorten, darunter beide Kartenecken, die Anfahrt und eine geänderte Abfahrt prüfen. Alle sechs Richtungen verwenden dieselbe Ladestelle. Die Fahrzeugposition bleibt auch zwischen den Simulationsschritten auf der Oberfläche.
4. Mit `tools/Test-Presentation.ps1 -CourierSpacingOnly` den Abstand der Modelle bei gemeinsamen Fahrten und Gegenverkehr prüfen. Die Playerprüfungen laufen auf einem separaten Windows-Desktop.

Der Windows-Build 1.0.39 bestand 263 Kernprüfungen. Der isolierte Player bestätigte 25 Prüfungen zur Versorgung, 190 zum Fahrzeugabstand und 139 zur Kugeloberfläche. Beim Wechsel vom Entladen zur Abfahrt über eine andere Nachbarzelle lagen die Haltepunkte an allen drei geprüften Lagerstandorten weniger als 0,001 Welteinheiten auseinander.

## TEST-057 · Sichtbarer Planet beim Kamerawechsel

Mit `tools/Test-Presentation.ps1 -FlightOnly` den Windows-Player auf einem separaten Desktop starten. Von Aster und einem Gasriesen jeweils den Anflug und die Rückkehr über Tab prüfen. Im Übergangsabschnitt zwischen 38 und 78 Prozent der Flugzeit aus jedem fertig gezeichneten Bild einen zentralen Ausschnitt von 240 × 144 Pixeln lesen. Die Standardabweichung der Helligkeit muss in jedem Ausschnitt mindestens zwei von 255 Stufen betragen. Pro Flugrichtung ein vollständiges Übergangsbild sichern.

Nach jedem Rückflug Fokus und Zoom mit dem Zustand vor dem Anflug vergleichen. Einen begonnenen Ladevorgang durch einen direkten Ansichtswechsel beenden und beide Flugrichtungen mit Esc abkürzen. Der pausierte Spielstand muss beim Vergleich identisch bleiben.

Der Vergleich mit der bisherigen Blende ergab 66 strukturarme Einzelbilder in vier Flügen. Mit Version 1.0.40 waren im selben Test alle 175 ausgewerteten Übergangsbilder erkennbar strukturiert. Auf Aster entfielen 47 Bilder auf den Anflug und 44 auf den Rückflug, auf dem Gasriesen Zephyr 41 und 43. Die niedrigste gemessene Helligkeitsstreuung lag bei 8,91. Die 263 Kernprüfungen bestanden ebenfalls.

Seit 1.0.41 erfasst derselbe Test auch die sichtbare Bewegung. Er vergleicht den Kameraausschnitt in Planetenradien und die Helligkeitsänderung zwischen aufeinanderfolgenden Bildern. Ein Stillstand von 50 ms oder eine Zoomumkehr von mehr als 0,15 Prozent im Übergang lässt die Prüfung fehlschlagen. Auf Zephyr beginnt der Rückflug bei vollständig herausgezoomter Koloniekamera.

Beim Vergleichsbuild blieb der Kameraausschnitt während der vier Übergänge für 284 bis 466 ms stehen. Im Windows-Player 1.0.41 zeigten alle 169 ausgewerteten Übergangsbilder Weltstruktur. Die Messung ergab in beiden Flugrichtungen auf beiden Planeten 0 ms Stillstand und keine Zoomumkehr.

## TEST-058 · Drehimpuls, Systemhimmel und Nachtlicht

Im isolierten Windows-Player mit `tools/Test-Presentation.ps1 -SurfaceEdgeOnly` an einem tatsächlichen Geländepunkt ziehen. Im ersten Bild nur einen Teil des Mauswegs zurücklegen. Bei bewegter Maus loslassen und Endabweichung sowie Nachlauf messen. Den Versuch mit einem vor dem Loslassen angehaltenen Zeiger wiederholen. Die Kamera muss beim Loslassen am erreichten Ausschnitt halten.

Dieselbe Kolonie mit feststehender Kamera zu verschiedenen Simulationszeiten betrachten. Die Stellung eines Nachbarplaneten mit seiner relativen Orbitalposition vergleichen. Den Zentralstern neben den Planetenrand drehen und hinter dem Gelände verdecken. Tagsüber und nachts die Beleuchtung an einem Hauptquartier, einem Fahrzeug und einem Fußtrupp prüfen. Zwei Nachtbilder derselben Geometrie mit ein- und ausgeschalteten Lichtquellen auf tatsächlich erhellte Bildpunkte vergleichen.

Im Windows-Build 1.0.42 blieb die zusätzliche Abweichung beim bewegten Loslassen im Test unter sechs Pixeln. Nach dem Loslassen des ruhenden Zeigers blieb der Kamerawinkel innerhalb der Messtoleranz von 0,05 Grad konstant. In der Nachtaufnahme waren mit Hoflaterne, Fahrzeug- und Helmscheinwerfer 5.984 der abgetasteten Bildpunkte erkennbar heller als im Kontrollbild. Abgetastet wurde jeder vierte Pixel. Der Oberflächenlauf und alle 263 Kernprüfungen bestanden.

## TEST-059 · Erkundung, Sonnenrichtung und Mondphasen

Mit `tools/Test-Core.ps1` prüfen, welche Zellen eine Fraktion nach einem Späherbesuch, an Kartenübergängen, hinter einer Mauer und durch geteilte Sensoren kennt. Speichern und Laden muss die Erkundung erhalten. Bei einem älteren Spielstand darf die Initialisierung nur aktuell einsehbare Zellen kartieren.

Mit `tools/Test-Presentation.ps1 -SurfaceEdgeOnly` dieselbe unbekannte Wabe bei Mittag und Nacht aufnehmen und die Helligkeit im gleichen Bildausschnitt messen. Einen Späher hinbringen und wieder abziehen. Das Relief bleibt kartiert, das fremde Gebäude verschwindet. Im herausgezoomten Globus muss die feine Schraffur ausblenden.

Bei feststehender Koloniekamera einen Hintergrundstern und eine markante Bodenstelle während vier Sekunden Spielzeit und anschließend bei Pause verfolgen. Die Richtung der gezeichneten Sonne mit dem tatsächlichen Gelände-Licht vergleichen. Khepri von Nereid aus bei vier aus den Bahndaten ermittelten Beleuchtungswinkeln aufnehmen. Im Halbmond und in der Sichel muss die sonnenzugewandte Seite im gerenderten Bild heller sein. Die Mitte des Vollmondes muss heller als die des Neumondes sein.

Im Windows-Player 1.0.43 wanderte der Hintergrundstern in vier Sekunden Spielzeit um 15,2 Pixel. Die Bodenmarke blieb innerhalb von 0,1 Pixel stabil. Über zwei Eigenrotationen lagen Richtung der sichtbaren Sonne und Richtung der Gelände-Lichtquelle bei allen 48 Stichproben innerhalb von 0,05 Grad. Die Mondposition bewegte sich auch im Zeitintervall zwischen zwei Simulationsticks. Die mittlere Helligkeit derselben unbekannten Geländestelle betrug auf einer Skala von 0 bis 1 mittags 0,353 und nachts 0,155. Khepris Scheibenmitte erreichte bei Neumond 0,012 und bei Vollmond 0,347. Bei Sichel und Halbmond war die sonnenzugewandte Seite um 0,165 bzw. 0,404 heller als die gegenüberliegende Seite.

Für D-088 die Aufnahme `colony-sun-flare.png` aus demselben Oberflächentest in 1.0.43 und 1.0.44 bei 1440 × 900 Pixeln vergleichen. Die zusammenhängende helle Sonnenscheibe (alle drei RGB-Kanäle mindestens 200 von 255) wuchs von 25 × 21 auf 50 × 42 Pixel. Ihr Mittelpunkt lag in beiden Aufnahmen bei (122, 636).

## TEST-060 · Kartierte Umlaufbahnen und M15-Abnahme

Eine pausierte Kopie eines Spielstands mit mindestens einem unbekannten Planeten in der Systemansicht öffnen. Unbekannte Planeten haben eine sichtbare gestrichelte Bahn und bleiben unauswählbar. Das Abschalten der äußersten unbekannten Bahn muss im Vergleichsbild mehr als 100 sichtbar hellere Linienpixel entfernen. Nach regulärer Erkundung zeigt ein besiedelter Mond sein Modell und die durchgezogene Bahn. Systemkarte und Hauptansicht verwenden dieselben Ellipsen.

Beide Kapitel gemäß TEST-051 im Windows-Spiel abschließen. Für F05 die reguläre Partie mit Seed 8026 starten. Derselbe Referenzspieler wie im Kerntest gibt seine Befehle abhängig vom tatsächlichen Warenbestand, Baufortschritt und Kampfverlauf im Player. Beide Varianten zweigen nach dem wirtschaftlichen Aufbau aus dem gemeinsam erspielten Stand ab. Für beide Varianten Torabschluss, Gewinner, Ergebnisanzeige und Wiederladen des Siegstands prüfen. Der Alleinsieg gehört Fraktion 1, der Koalitionssieg den Fraktionen 1 und 3. Messprofile nach T-052 und Installerprüfung ergänzen die Abnahme. [Ablauf und Plattformen](M15_NACHWEIS.md)

## TEST-061 · Gewässer, Werft und Brückenverkehr

Mit `tools/Test-Core.ps1` die verbundenen Gewässer mehrerer Startwelten prüfen. Werft, Flussbrücke und Boot im normalen Spiel bestellen und beliefern. Die Fahrt vor dem See speichern, den Stand laden und bis zur Ankunft fortsetzen. Einen Panzer über die Brücke fahren lassen, während das Boot darunter liegt. Die direkte Frachtroute zwischen den Ufern muss die fertiggestellte Brücke verwenden. Mit Beginn des Rückbaus schließt die Fahrbahn.

Nach dem Windows-Build mit `tools/Test-Presentation.ps1 -WaterOnly` den vom Kerntest gespeicherten Stand im Player öffnen. Brücke, schwimmendes Boot und Werftkatalog aufnehmen. Für D-091 mit `tools/Test-Presentation.ps1 -SurfaceEdgeOnly` die vier Mondphasen aus TEST-059 aufnehmen und die Scheibenmitte bei nahezu neuem Mond auf sichtbares Restlicht prüfen. Aus beiden Richtungen am selben Spielzeitpunkt die Scheibendurchmesser von Nereid und Khepri mit gleicher Kameraprojektion in Pixeln messen. Der Quotient muss den Weltradien entsprechen. Mit `tools/Test-Presentation.ps1 -SupplyNetworkOnly` den Endpunkt der sichtbaren Fahrspur mit dem tatsächlichen Haltepunkt des abladenden Transporters an der Baustelle vergleichen.

Bei 1440 × 900 Pixeln ergaben die Gegenaufnahmen in 1.0.46 für Khepri 76 Pixel und für Nereid 246 Pixel Durchmesser. Die Mitte des beinahe neuen Mondes erreichte eine normierte Helligkeit von 0,082, bei Vollmond 0,578. Die gemessene Nutzungsspur an der Baustelle endete innerhalb von 0,001 Kartenfeldern am Entladepunkt.

## TEST-062 · Physikalische Planeten- und Mondbahnen

**SPACE-002/003, D-094.** Mit `tools/Test-Core.ps1` Erde–Sonne bei 1 AE und Erde–Mond bei 384.400 km prüfen. Nach Rückrechnung in astronomische Zeit ergeben sich rund 365,26 und 27,3 Tage. Für jede Welt des Standardsystems, der Referenzpartie und beider Sprungsysteme die Umlaufzeit aus der Summe der Gravitationsparameter und der physischen großen Halbachse unabhängig nachrechnen. Die aktuelle Kartenrichtung mit der physischen relativen Position vergleichen. Zu enge und zu weite Mondbahnen müssen beim Laden oder Speichern auch mit mathematisch passender Umlaufzeit scheitern.

Im Standardsystem hat Khepri eine große Halbachse von rund 648.549 km. Ein Nereid-Jahr umfasst rund 10,494 siderische Mondumläufe. Bei Pause und einem Speicher-Lade-Wechsel bleibt die Bahnstellung erhalten. Für alte Spielstände beide verbundenen Systeme am gespeicherten Zeitpunkt einschließlich des angebrochenen Simulationsticks vergleichen.

Nach `tools/Unity.ps1 -Action Build` mit `tools/Test-Presentation.ps1 -SurfaceEdgeOnly` die vier Mondphasen, die Richtung des einfallenden Sternlichts und das sichtbare Größenverhältnis beim wechselseitigen Blick von Mond und Planet im Windows-Player prüfen.

**Geprüft mit 1.0.47.** Alle 268 Core-Tests bestanden. Der isolierte Windows-Player zeigte die vier erwarteten Mondphasen. Mit derselben Kameraeinstellung maß der Test Khepri von Nereid aus mit 76 Pixeln und Nereid von Khepri aus mit 248 Pixeln Durchmesser. Die Beleuchtungsrichtung am Boden stimmte auch auf Khepri mit der physischen Richtung zum Stern überein.

## TEST-063 · Sonnensystem der ersten Mission

Mit `tools/Test-Core.ps1` das erste Kapitel erzeugen und alle 18 Welten anhand von Namen, Eltern und Größe prüfen. Umlaufzeit von Erde und Mond sowie die Drehrichtung Tritons prüfen. Der Hauptgürtel liegt zwischen Mars und Jupiter. Auf den Eisriesen sind Bergwerke gesperrt und atmosphärischer Wasserstoff vorhanden. Die Erde muss befahrbares Meer, feste Kontinente und passierbare Startflächen besitzen. Ein Flugziel bei 30 AE darf nach dem Laden erhalten bleiben. Der Himmelskatalog erlaubt den Blick auf Neptun bei weiterhin unbekannter taktischer Lage.

Nach `tools/Unity.ps1 -Action Build` mit `tools/Test-Presentation.ps1 -CampaignOnly` über das reguläre Startmenü die Mission öffnen. Karten aller Welten, Saturnringe und Kamera bis Neptun prüfen. Erde, Merkur, Venus, Mars, Io, Europa, Titan und Uranus im Player öffnen und ihre Oberflächen aufnehmen. Auf der Erde eine Hydroponik bauen, während der Bauzeit speichern, den Auftrag nach dem Laden abschließen und den Folgekonvoi nach Vesper spielen.

**Windows-Nachweis für 1.0.48.** Der isolierte Kampagnenlauf hat alle 18 globalen Farbkarten, acht unterschiedliche Oberflächenansichten, den Saturnring und die Kamerafahrt bis Neptun geprüft. Beide Kampagnenkapitel einschließlich Speichern, Laden und Freischaltung wurden im gebauten Player abgeschlossen.

## TEST-064 · Planetenansicht und Ringe

`tools/Test-Core.ps1` prüft die Wabenzahl der Erde, die Lage von Sahara und Atlantik, die Startbauplätze, die Reihenfolge der acht Planetenjahre sowie den Flächensatz auf einer elliptischen Bahn.

Nach `tools/Unity.ps1 -Action Build` prüft `tools/Test-Presentation.ps1 -CampaignOnly` im gebauten Player die von der Erde aus sichtbaren Winkeldurchmesser. Für die Verdeckungsprobe wird die Mondscheibe in zwei Testbildern vor und hinter der Sonne platziert. Der Test vergleicht die Helligkeit im Zentrum beider Bilder. Auf den vier Riesenplaneten müssen die lokalen Ringe dasselbe radiale Profil wie im Orbit besitzen. Von Titan aus sollen die Saturnringe nahe an ihrer Kante erscheinen.

`tools/Test-Presentation.ps1 -FlightOnly` vergleicht Blickrichtung und globale Farbkarte beim Anflug und Rückflug und prüft die Bildfolge auf schwarze oder eingefrorene Frames. `tools/Test-Presentation.ps1 -SurfaceEdgeOnly` prüft den Globus bis über die Kartennähte hinweg, den Tag-Nacht-Wechsel und die Mondphasen. Für die Pixelmessung der kleinen Scheiben verwendet der Test die Himmelskamera mit einem engeren Bildwinkel.

**Windows-Nachweis für 1.0.49.** Im Testlauf betrugen die Winkeldurchmesser von der Erde aus 0,542° für die Sonne und 0,498° für den Mond. Von Titan aus betrug der Öffnungswinkel der Saturnringe 0,35°. In den vier geprüften An- und Abflügen stimmten Ausrichtung und Farbkarte bei der Übergabe überein. Alle 167 ausgewerteten Übergangsbilder zeigten Weltdetails.

### TEST-065 · Kugelraster, Bauplätze und Listenanflug

Mit tools/Test-Core.ps1 die Nachbarschaften, die zwölf Fünfecke und die Rückprojektion jeder Zellmitte prüfen. Ein frei versetztes, um 75 Grad gedrehtes Lager bauen, speichern und laden. Ein überlappendes Fundament im Nachbarfeld muss abgelehnt werden. Bei der Lieferung und beim Bau muss das Fahrzeug die richtige Zufahrt erreichen.

Nach dem Windows-Build prüft tools/Test-Presentation.ps1 -SurfaceEdgeOnly die Polgebiete, Kartennähte und Ladeschleusen auf dem gerenderten Globus. Der Listenanflug gehört zu -InteractionOnly und -PolishOnly. Eine Einfachauswahl im Sonnensystem verfolgt das Ziel, ein Doppelklick landet. Von einer anderen Oberfläche aus muss auch der zweite Flugabschnitt am gewählten Ziel enden. Bei -CampaignOnly wird die erdzugewandte Seite des Mondes an 32 gleichmäßig über den Umlauf verteilten Zeitpunkten geprüft.

Windows-Nachweis für 1.0.50: Alle 271 Core-Tests bestanden. Vier An- und Abflüge lieferten in 1.040 geprüften Übergangsbildern sichtbare Weltdetails. Die Grafikprüfung kontrollierte beide Listenanflüge und die erdzugewandte Mondseite an 32 Bahnpositionen.

### TEST-066 · Baufelder, Fahrwege und Direktflug

Mit tools/Test-Core.ps1 die Flächen aller 18 Sol-Welten, den Kampagnenstart auf trockenem Land, die Belegung desselben Feldes, das Speichern gedrehter Fundamente und die freie Fahrt von Panzer und Boot über eine Kartennaht prüfen. Für Fracht- und Baufahrzeuge auch eine vorübergehend blockierte Fahrt speichern und fortsetzen.

Im Windows-Player den Doppelklick von einer geöffneten Oberfläche auf einen anderen bekannten Himmelskörper auslösen. Start und Ziel müssen kurz zentriert erscheinen, die Zwischenfahrt bleibt eng gerahmt. Mit R und T muss die Bauvorschau auf derselben Zelle in beide Richtungen um jeweils 60 Grad drehen. Beide Bedienabläufe prüft `tools/Test-Presentation.ps1 -InteractionOnly`.

Unter Windows bestanden für 1.0.51 alle 272 Core-Tests. Der gebaute Player bestand die Interaktions-, Kampagnen- und Oberflächenprüfungen einschließlich der Polregionen und Kartennähte. `tools/Test-Presentation.ps1 -FlightOnly` erfasste bei vier An- und Abflügen 704 Übergangsbilder mit sichtbarer Landschaft oder Weltraumszene.

Der vollständige Playerdurchlauf speichert die Verteidigungskarte nach dem Rückzug des Panzers. Beim Laden müssen die Transporter dieselben Positionen auf ihren Fahrspuren einnehmen. Der wiederhergestellte Spielstand einschließlich aller Befehle muss mit dem gespeicherten übereinstimmen.

### TEST-067 · Spieltempo und Planetenoberflächen

Mit `tools/Test-Core.ps1` die Erdrotation bei 1× und 10×, den aktiven Terrainhöchstwert bei gespeichertem Systemtempo 10×, den unveränderten Wirtschaftsablauf bei gleicher Simulationszeit sowie die Speicherung der Stufen 4× und 10× prüfen. Die Erde muss nach 600 realen Sekunden bei 1× eine volle Drehung abgeschlossen haben. Ein Ansichtswechsel oder die Wahl einer Stufe im pausierten Spiel darf keinen Tick auslösen.

Im gebauten Windows-Player prüfen `tools/Test-Presentation.ps1 -SessionUiOnly` und `-CampaignOnly` die Ansichtsgrenzen, die Rückkehr zum gewählten Systemtempo, die Erdrotation und die Wolkenschicht. Bei `-SurfaceEdgeOnly` muss der Vergleich mit ausgeschaltetem Raster nur auf erkundetem Terrain einen Kontrast ergeben. `-SupplyNetworkOnly` vergleicht die Nutzungsspuren mit der Fahrt bis an die Ladeschleuse. `-PolishOnly` prüft die Proportionen der Kettenabdrücke und die gestaffelte Oberflächenvorbereitung. Bei `-FlightOnly` und `-InteractionOnly` müssen Anflug, Kurve und Übergabe an die Zieloberfläche bis zur Landung sichtbar bleiben.

Mit `tools/Test-Core.ps1` bestanden in 1.0.52 alle 272 Core-Prüfungen. Im isolierten Windows-Player zeigten alle 719 geprüften Übergangsbilder bei vier An- und Abflügen Weltdetails. Die längste gemessene Gelände-Vorbereitung pro Bild betrug 26,2 ms, das 95. Perzentil der Bildzeiten auf dem vorbereiteten Terrain 7,1 ms. Der Rastervergleich ergab auf unbekanntem Gelände null Kontrast. Die Abweichung zwischen gemessenen Transporterpositionen und gezeichneter Spur blieb im geprüften Anflug unter 0,05 Spieleinheiten. Die Kampagnenprüfung erfasste nach einer Erddrehung eine veränderte Wolkendecke bei festgehaltener Kamera und Beleuchtung.

### TEST-068 · Flussbett, Maueranschlüsse, Nachtbeleuchtung und freie Sol-Prüfkarte

Mit `tools/Test-Presentation.ps1 -WaterOnly` den gebauten Player mit der Flussfixture prüfen. Der Vergleich zweier Aufnahmen bei umgeschalteter Rasteroption maskiert die tatsächlich vom Wasser bedeckten Pixel. Auf der Fahrt unter der Brücke bis in den See müssen Gewässer, Ufer, Boot und Anlegestelle erhalten bleiben.

`-InteractionOnly` prüft geschlossene Mauerringe, vier Turmtypen, die Öffnung eines Tors sowie die um 120 Grad gedrehte Vorschau zwischen einem Tor und einem Turm auf benachbarten geodätischen Baufeldern. `-SurfaceEdgeOnly` prüft Kartenübergänge und vergleicht das nächtliche Kontrollzentrum mit derselben Aufnahme bei ausgeblendeten Lichtleisten. `-SessionUiOnly` und die Core-Prüfung der freien Sol-Karte prüfen die acht Planeten, zehn Monde und sieben endlichen Startvorräte. Nach Ablauf einer Kampagnenfrist und erneutem Laden muss diese Partie weiterlaufen.

In 1.0.52 bestanden mit der freien Sol-Karte alle 273 Core-Prüfungen. Im Windows-Player blieb der Fluss bei umgeschalteter Rasteranzeige in allen 67.194 geprüften Wasserpixeln gleich. Das Wassermodell der Prüfkarte umfasst 56.560 Dreiecke bei insgesamt 549.270 Geländedreiecken. Die drei Dachleuchten des Kontrollzentrums hellten bei Nacht 194 Bildpunkte auf. In vier Kameraflügen zeigten alle 1.713 geprüften Bilder Weltdetails.

Auf einem i7-13700 mit RTX 3060 Ti benötigte die Startsimulation bei identischem Referenzszenario über 5.000 Ticks vor der Wiederverwendung des Geländeprüfwerts 3,30 ms pro Tick im 95. Perzentil, danach 0,81 ms. Im geladenen Siegspiel mit 100 Gebäuden betrug das 95. Perzentil 2,86 ms pro Tick. Bei pausierter Simulation und 1.440 × 900 Pixeln lagen die getrennt erfassten Bildzeiten bei 3,30 ms im System und 5,87 ms auf der Oberfläche.

### TEST-069 · Fahrwege, Spieltempo und Mauerumbau

Die Kernprüfung vergleicht bei 1× zehn reale Minuten mit 300 Sekunden Spielzeit und einer siderischen Erddrehung. Ein Spielstand aus 1.0.52 muss seinen Himmel einschließlich des angebrochenen Ticks in beiden verbundenen Systemen beibehalten. Beim Transport darf eine freie Verbindung durch ein seitliches Gebäude keinen Umweg erhalten. Ein Gebäude mitten auf der Strecke muss das Fahrzeug mit ausreichendem Abstand passieren. Ein nachträgliches Geländehindernis muss eine Umfahrung aus der aktuellen Position auslösen.

Im Windows-Spieler prüft `tools/Test-Presentation.ps1 -CourierSpacingOnly` vier Fahrzeuge auf Modellabstand und begrenzte Geschwindigkeit beim Begegnen und Einscheren. Mit `-ReferenceSave <Kopie>` lässt sich zusätzlich eine Kolonie mit offenen Baustellen fortsetzen. `-InteractionOnly` prüft die Turmvorschau auf einer fertigen eigenen Mauer und den normalen Bauauftrag am selben Ort. Der Core-Test prüft auch Kosten, Fertigstellung, Besitzgrenzen und die Fortsetzung nach dem Laden.

Nachweis mit einer Kopie von Speicherplatz 1 vom 6. Dezember 2026: Die Erdkolonie begann bei Tick 6131 mit zwei offenen Mauerbaustellen und einer offenen Flugabwehrstellung. In 1.0.52 blieben alle drei nach weiteren 3.600 Ticks offen. Der Windows-Spieler von 1.0.53 stellte alle drei nach 485 Ticks fertig.

### TEST-070 · Gebäudeauswahl, Warenumschlag und gesperrte Baustellen

Zwei verschiedene Baufelder innerhalb derselben Geländeatlaszelle müssen sich getrennt auswählen lassen. Im Slot-1-Nachweis wird jedes der 45 eigenen Gebäude nahe jeder Feldkante angeklickt. Derselbe Spielstand enthielt 25 offene Baustellen. Im ursprünglichen Stand kreisten das Baufahrzeug zu Mauer 203 und der beladene Transporter zu Mauer 222 über weitere 3.600 Ticks. Im Windows-Spieler von 1.0.54 wurden auf der Kopie alle 25 Bauaufträge nach 2.106 weiteren Ticks fertig. Alle 270 Klicks wählten das jeweils belegte Baufeld aus.

Ein gemeinsamer Bodenbefehl vergibt die sichtbaren Zielfelder bereits vor dem ersten Bewegungstakt. Sechs Panzer müssen ihre unterschiedlichen Felder neben einem belegten Feld auch nach einem Speicherzyklus erreichen. Die Zielprüfung akzeptiert die gepackten Feldnummern aller 20 Ikosaederflächen, auch beim Laden. Ein weiterer Panzer muss die freie Zelle zwischen zwei abgestellten Panzern in allen drei Achsrichtungen durchfahren können. Gegenverkehr wird auf offenem Weg, neben einer Werkstatt und in einer Engstelle an einer Mauer geprüft. Mit `tools/Test-Presentation.ps1 -TankGateOnly -ReferenceSave <Kopie>` lässt sich die Partie aus Slot 3 bei Tick 13975 nachspielen. Panzer 442 muss Feld 505879 ohne neuen Befehl erreichen. Ein Rechtsklick in den Mauerring muss fünf Zielfelder vergeben. Alle fünf Panzer müssen die Öffnung von Tor 222 passieren und auf ihrem jeweils zugewiesenen Feld anhalten. Die Kernprüfung schließt das Tor durch ein Mauersegment, öffnet den Zugang wieder und lädt die laufende Fahrt aus einem Spielstand. In Slot 3 wird die Position des fahrenden Transportermodells in vier Teilbildern je Simulationstakt mit seiner Fahrstrecke verglichen. Beim Entladen muss die Kiste am stehenden Fahrzeug die Ladefläche verlassen.

Eine gesonderte Geländesperre trennt während der Fahrt eine Baustelle ab. Die Prüfung kontrolliert die rote Schrift „Unzugänglich“, den langsam pulsierenden Feldrand und das Verschwinden beider Hinweise nach Freigabe, die Rückfahrt mit der tatsächlichen Ladung, andere Bauaufträge und die Wiederaufnahme nach Öffnen des Zugangs. Ein Speicherzyklus auf der Rückfahrt muss die Reservierungen erhalten. Der sichtbare Umschlag wird über `tools/Test-Presentation.ps1 -SupplyNetworkOnly` geprüft. Mit `-CourierSpacingOnly -ReferenceSave <Kopie>` lassen sich die Klick- und Verkehrsfälle nachspielen. `-InteractionOnly` prüft die Umbauvorschau und `-PolishOnly` die Bauphasen im Windows-Spieler.

Eine Kopie von Slot 3 bei Tick 6809 enthält das fertige Tor 222 und die offene Kaserne 360. Mit geschlossener Ersatzmauer bleibt die Kaserne unzugänglich. Mit dem Tor fahren drei Materialtransporte und ein Baufahrzeug durch die Öffnung. Die Kaserne ist nach 552 weiteren Ticks fertig. Die Torvorschau und das aus einer weiteren Mauer fertiggestellte Tor müssen in der gleichen Achse stehen.

LOG-019 prüft die neunte, zehnte, fünfzigste und einundfünfzigste Durchfahrt sowie zeitlich verteilte Einzelpassagen. Gegenverkehr zählt auf derselben Strecke. Asphalt überdauert Speichern und Laden sowie lange Stilllegung. Der Test prüft Straßenrückbau, Überbauung und Flächenfeuer. Im isolierten Player werden die Fahrtrichtung beider Fahrzeugtypen beim Ausweichen und die genutzte Zufahrt bis zur Gebäudekante geprüft.

Eine Kopie von Slot 3 bei Tick 10088 enthält eine fertige Kolonie mit Mauerring und Tor. Im isolierten Windows-Spieler eine freie Außenzelle für eine Solaranlage prüfen, das Tor in der Testkopie durch eine geschlossene Mauer ersetzen und wieder öffnen. Die Vorschau muss von Grün auf Rot und wieder auf Grün wechseln. Den Bauauftrag anschließend erteilen und bis zur fertig belieferten und gebauten Solaranlage verfolgen. Am gespeicherten Tor dürfen weder Mast noch Hoflaterne in der Durchfahrt stehen. Ausführung mit `tools/Test-Presentation.ps1 -CourierSpacingOnly -ReferenceSave <Kopie-von-Slot-3>`. Das Playerprotokoll nennt die längste gemessene Vorschauprüfung einschließlich Modellaktualisierung.

Beim Wechsel vom Entladen zur Rückfahrt bleibt der Transporter bis zur ersten freien Bewegung angedockt. Der KI-Startwert 2026 prüft diesen Fall mit Infanterie vor dem Ladeplatz und einem gültigen Spielstand nach 24.000 Ticks.

Die Rückfahrtprüfung ab Tick 10674 in einer Kopie von Slot 3 verfolgt die tatsächlich dargestellten Modelle bis zur Garage. Zwei Transporter und das Baufahrzeug beliefern beziehungsweise bauen eine Solaranlage außerhalb des Mauerrings. Auf dem Rückweg müssen Fracht und Baugerät die Öffnung von Tor 222 passieren. Die Prüfung kontrolliert jeden beobachteten Abschnitt einschließlich der letzten Einfahrt auf Überschneidungen des Fahrzeugrumpfs mit Mauerstücken und Torpfosten. Aufruf wie oben mit einer Kopie von Slot 3.

`tools/Test-Presentation.ps1 -SessionUiOnly` prüft das asynchrone Speichern, bestätigtes Überschreiben, Wiederherstellen der Sicherung und den Erhalt der laufenden Partie bei einem beschädigten Stand. Mit `-ReferenceSave <Kopie-von-Slot-3>` zählt der Windows-Spieler zusätzlich die während des Ladens und Speicherns gerenderten Frames. Im lokalen Vergleich mit Kopien von drei Hauptständen und drei Sicherungen benötigte die frühere vollständige Prüfung für acht Einträge 3549 ms, das Lesen der Dateibelegung 1,4 ms. Die separate Prüfung von Slot 3 und seiner Sicherung benötigte 1309 ms. Im isolierten Windows-Spieler öffnete sich das Menü mit einer Kopie von Slot 3 in 0,3 ms. Der Spieler zeichnete während des Ladens und Speicherns weiter Frames. Auf dem Rückweg schnitt Fahrzeug 412 im Vergleichslauf bei Tick 10758 die Befestigung. Mit der Korrektur blieben alle 503 beobachteten Fahrtabschnitte frei, und alle drei Fahrzeuge erreichten durch das Tor ihre Garage.

### TEST-071 · Wegfindung und Kolonielogistik unter Last

**M16/P29 · Prüfstand.** Die Referenz ist eine unveränderte Kopie von Slot 3 bei Tick 21795 auf der Erde. Die Kolonie hat fünf Panzer, 42 Mauerstücke, ein Tor, eine Kaserne und ein Fahrzeugwerk. Die SHA-256-Prüfsumme der Kopie ist `2651C98AB1A28F6372CD1CCE69006178D2F70FFCBD2CE78808B699909673B42B`. Der Windows-Spieler lädt die Kopie in sein separates Testverzeichnis.

1. Einen gemeinsamen Fahrbefehl in den Mauerring und im selben Takt je zwei reguläre Rekrutierungsaufträge für Panzer und Infanterie erteilen. Der erste Panzer muss binnen zehn Takten anfahren.
2. Sobald alle fünf Panzer im Mittelpunkt ihres jeweils reservierten Feldes stehen, die Gruppe zu einem Außenfeld hinter der gegenüberliegenden Mauer schicken. In beiden Richtungen muss jede Fahrzeughülle das Tor passieren. Jeder Fahrschritt wird gegen die festen Hindernisse geprüft.
3. Mindestens zwei Transporter müssen gleichzeitig unterwegs sein. Ihre tatsächlichen Fahrpositionen dürfen weder eine Mauer schneiden noch zum Anfang einer früheren Route springen. Alle 14 Ladungen müssen den Umschlag erreichen. Nach der Ausfahrt der Panzer muss die Kolonie mindestens 20 Takte ohne offene Fahrt bleiben. Für beide Fahrbefehle und die Lieferungen zusammen gelten höchstens 2200 Takte.
4. Den bereits ausgebildeten Trupp vom Kasernenausgang abziehen. Zwei neue Panzer und zwei neue Infanterietrupps müssen auf dem Gelände stehen. Zum Abschluss die Ressourcen- und Spielstandintegrität prüfen.

**Nachweis in 1.0.55.** Im Vergleichslauf mit 1.0.54 endete die Beobachtung nach 2200 Takten mit acht Entladungen, zwei festsitzenden Transportern und offenen Fahrbefehlen. In 1.0.55 begann die erste Bewegung nach sieben Takten. Alle fünf Panzer standen nach 831 Takten innen und nach 1101 Takten außen auf den zugewiesenen Feldern. Drei Transporter übernahmen 14 Lieferungen, in der Spitze waren alle drei gleichzeitig unterwegs. Die letzte Rückfahrt und die 20 ruhigen Takte waren bei Takt 1202 abgeschlossen.

Im gebauten Windows-Spieler bei 1440 × 900 dauerten die beiden Gruppenbefehle im Simulationskern 10,00 und 0,22 ms. Das 95. Perzentil lag bei 1,18 ms pro Simulationstakt und 7,47 ms pro gerendertem Bild mit einem Simulationstakt. Der längste einzelne Takt dauerte 174,80 ms. Die Bildmessung lässt die Aufnahme des Prüfbilds aus. Die Budgets aus T-052 betragen 20 ms pro Takt und 33,3 ms pro Bild für das 95. Perzentil.

```powershell
./tools/Test-Core.ps1
./tools/Unity.ps1 -Action Build
./tools/Test-Presentation.ps1 -ColonyTrafficOnly -ReferenceSave TestResults/Reference/m16-slot3.json
```

Die Spielerkontrolle benötigt die angegebene Spielstandkopie. Der automatisierte Core-Test erzeugt eine eigene Kolonie mit einem abgestellten Panzer auf der Lieferstrecke und prüft freie Umfahrung, Abstand, Fahrgeschwindigkeit und Ankunft am Gebäude.

## TEST-072 · Flottenpatrouille

**M17/P30 · CORE-012.** Zwei Schiffe erhalten in taktischer Pause denselben Wendepunkt. Nach dem Fortsetzen fliegen beide mindestens zweimal hin und zurück. Ihre Ausgangspunkte bleiben getrennt. Der Test prüft die tatsächliche Bewegung und die Abstände auf der Strecke.

1. Während des ersten Rückflugs die Prognose mit dem Ausgangspunkt vergleichen. Speichern und Laden müssen nach acht weiteren Takten denselben Simulationszustand ergeben.
2. Ein Ziel außerhalb des Systems und ein Stoppbefehl eines fremden Eigentümers werden abgelehnt. Ein Schiff beendet die Patrouille auf eigenen Befehl, das andere erreicht das Ziel eines neuen Flugauftrags. Ein beladener Frachter behält die Ladung. Ein leerer Frachter kann von der Patrouille in die automatische Versorgung wechseln.
3. Im gebauten Windows-Spieler am Wendepunkt mit Strg + Rechtsklick die Patrouille starten, die Kolonie besuchen und nach der Umkehr speichern und laden. Das Schiff erneut auswählen und den grünen Prognosepfeil kontrollieren. Die Patrouille im Schiffsmenü beenden und von dort einen neuen Wendepunkt wählen.

Ausführung im Projektverzeichnis mit `tools/Test-Core.ps1`, `tools/Unity.ps1 -Action Build` und `tools/Test-Presentation.ps1 -PatrolOnly`. Der Spielertest verwendet einen separaten Desktop und ein eigenes Speicherverzeichnis.

## TEST-073 · Bodenpatrouille, Raummaßstab und Kamera

1. Einen Panzer und einen Fußtrupp patrouillieren lassen. Beide müssen ihren eigenen Wendepunkt und Ausgangspunkt zweimal erreichen. Auf dem Rückweg speichern, laden und die Fortsetzung vergleichen. Einen Halte- und einen neuen Fahrbefehl erteilen. Im Spieler den Auftrag per Geländemenü starten, das Sonnensystem besuchen und nach der Umkehr den grünen Pfeil prüfen.
2. Für jede Schiffsklasse die Reisegeschwindigkeit mit einem Zehntel des früheren Werts vergleichen. Einen Spielstand mit früherem Flugimpuls laden. Gegenverkehr, Überholabstand, gesperrte Formationen, Frachtrampen, Beladung bei Stromausfall, Flottenpatrouille und Transporte in beide Richtungen prüfen.
3. Einen Hintergrundstern beim diagonalen Verschieben über einen Pixel an neun Zwischenpositionen rendern. Die kleinste integrierte Helligkeit muss mindestens 94 % der größten betragen. Mond und Sonne am Terrainhimmel mit ihrem physischen Durchmesser vergleichen. Mondphasen und das Größenverhältnis zwischen Mond und Mutterplanet bei identischer Projektion prüfen.
4. Bei gedrehter Systemkamera abseits der Bildmitte auf denselben Punkt ein- und auszoomen. Auf einer geneigten Kolonieansicht ein Geländemerkmal durch den Übergang zur Globusansicht und zurück verfolgen. Zulässige Bildschirmabweichung im System 0,1 Pixel, im Terrain 0,25 Pixel.
5. Ein Mausradschritt nach vorn verringert den Zoomwert im System um 10 %, auf der Oberfläche um 8 %.

Lokale Befehle nach dem Windows-Build sind `tools/Test-Core.ps1` sowie `tools/Test-Presentation.ps1` mit jeweils `-PatrolOnly`, `-CargoRocketOnly` und `-SkyOnly`. `tools/Package-Windows.ps1` erzeugt den lokalen Installer. `tools/Test-Installer.ps1` vergleicht den installierten Inhalt mit der ZIP-Datei und prüft die Deinstallation.

## TEST-074 · Forschungsrichtungen und Spezialisierungen

1. Die Forschungsübersicht in allen drei Oberflächenlayouts öffnen. In der eingepassten Ansicht müssen alle zehn Karten anklickbar sein. Den Baum vergrößern und horizontal verschieben. Ein Ziehen über eine Karte darf die Auswahl nicht ändern. Im verschobenen Zustand eine Spezialisierung anklicken. Escape schließt die Übersicht. Bei Feldinstandsetzung die fehlenden Vorarbeiten und die im Labor noch benötigten Proben ablesen. Das Betrachten darf keine Bestellung auslösen.
2. Infanterieausbildung mit angelieferten Waren erforschen und speichern. Nach dem Laden den Fortschritt einer bezahlten Kasernenrekrutierung mit dem Ausgangswert vergleichen. Die andere Fraktion behält ihre eigene Forschung.
3. Bodentransporter mit Frachtumschlag brauchen acht statt zehn Ticks zum Entladen. Die Ware muss bis zum letzten Tick beim Transporter bleiben. Die mobile Werkstatt muss ein Bauteil je Reparatur verbrauchen. Turmladeautomatik und verstärkte Mauern und Tore mit den gleichen Angriffen vor der Forschung vergleichen.
4. Über Koloniegründung und Kristalltransport eine Elektronikfabrik und anschließend das Sensorschiff mit tatsächlichen Gütern finanzieren. Der bestehende M4-Wirtschaftsdurchlauf deckt diesen Zweig ab.

Lokale Prüfung mit `tools/Test-Core.ps1` und nach dem Windows-Build mit `tools/Test-Presentation.ps1 -ResearchOnly`.

## TEST-075 · Mineralsignal, Fernmarker und Gefechtseffekte

1. Einen Gürtel mit einem Sensorschiff erkunden. Erst nach der Ortung kann die Fraktion den Nahscan beauftragen. Während des Scans speichern und laden. Die Spektralanalyse soll nach sechs Sekunden am Fundort im Baum erscheinen. Erst der bezahlte Laborauftrag ermöglicht die Fernmessung. Außerhalb der Reichweite erlischt die Messung. Andere Fraktionen behalten ihren eigenen Wissensstand.
2. Zwischen Nahansicht und mehreren Fernstufen wechseln. Flotten und Bodentruppen sollen ab 75 % der bisherigen orthografischen Sichtweite 28,8 Pixel große Symbole haben. Bei Fahrt und Kamerabewegung bleibt der Farbring konzentrisch zum Symbol. Eng stehende eigene Einheiten am Marker auswählen und zwischen Nah- und Fernansicht wechseln. In der Ferne erscheint pro sichtbarem Marker mit ausgewählten Einheiten genau ein Rahmen, in der Nähe wieder ein Rahmen je ausgewählter Einheit. Die Rückseite des Globus und verborgene Gegner dürfen keine Einheiten verraten. Die Solarausleger des Frachthafens folgen dem zehnprozentigen Flottenmaßstab.
3. Einen beobachteten Schuss, Mündungsfeuer und die Explosion eines zerstörten Bodenziels prüfen. Der Schuss folgt dem kurzen Weg zwischen den geographischen Positionen, einschließlich der Kartennaht. Feuerkern und Funken breiten sich im lokalen Raum um den Einschlag aus.

4. Transporter und Kettenfahrzeuge an freien und versperrten Kurven sowie bei der Richtungsumkehr prüfen. Sie müssen den Bogen mit dem Rumpf nachfahren und bei einer engen Wende am Standort drehen. Gegenverkehr und die Durchfahrt eines Tors müssen weiterhin funktionieren. Nach dem Ausweichen an einer Werkstatt muss der vorderste Transporter den Ladebereich verlassen können und den nachfolgenden Fahrzeugen die Ausfahrt freigeben.

Prüfaufrufe sind `tools/Test-Core.ps1`, `tools/Test-Presentation.ps1 -ResearchOnly`, `tools/Test-Presentation.ps1 -StrategicOnly` und `tools/Test-Presentation.ps1 -CargoRocketOnly`.

## TEST-076 · Kontrollzentrum, Waldwege und Speicheranzeige

1. Auf der eigenen Oberfläche herauszoomen. Das Kontrollzentrum trägt ein Gebäude mit Fahne als Symbol. Ein Klick wählt das Gebäude. Ein Doppelklick fliegt es mittig in der Nahansicht an.
2. Einen Panzer zwischen parkenden Verbündeten auf ein freies Zielfeld schicken. Bei verfügbarem Umweg können die Nachbarn stehen bleiben. Ist der Durchgang blockiert, dürfen eigene Einheiten Platz machen. Mauern und gesperrte Tore bleiben undurchlässig.
3. Panzer und Fußtruppe durch ein Waldstück schicken. Die Fahr- und Gehwege lassen Abstand zu den sichtbaren Stämmen. Beim Laden einer Erde aus Version 1.0.61 werden die natürlich erzeugten Waldflächen wiedererkannt.
4. Eine isolierte Kopie eines Spielstands laden und erneut speichern. In beiden Fenstern steht die helle Beschriftung mit Innenabstand mittig über dem Fortschrittsbalken.
5. In der Sonnensystemliste die Gebäude eines bekannten Planeten aufklappen und einen Raumhafen anklicken. Die Kamera landet am Gebäude. Mauern, Tore und verborgene Feindgebäude werden ausgelassen.
6. Vier Fußtrupps durch das einzige Tor einer geschlossenen Mauer und zurück schicken. In beiden Richtungen müssen alle das Tor passieren. Drei stehen getrennt auf der Zielwabe, der vierte auf einer Nachbarwabe. Eine vollständig ummauerte Kaserne hält den bezahlten Rekruten zurück, bis der Ausgang frei ist.
7. Aufstieg und Landung einer Frachtrakete verfolgen. Die Startwolke liegt an der Rampe und die Abgasspur an der Flugbahn. Einzelne Rauchpartikel behalten beim Schwenken ihre runde Form. Im pausierten Spiel bleibt die Wolke stehen.
8. Alle sieben Prüfkarten nacheinander öffnen und jeweils einen Simulationsschritt ausführen. Die Rückkehr zur vorherigen Partie muss wieder deren Speicherplatz aktivieren.

Für den gemischten Lasttest mit `-ColonyTrafficOnly` benötigt die Prüfkasernen-Tür einen freien Ausgang. In der alten M16-Referenz weist sie zur Außenmauer. Der Test richtet die Kaserne in seiner Arbeitskopie zum freien Innenhof aus und prüft dort die Durchgangsbreite. Der separate Tor-Test mit `-TankGateOnly` verwendet die tatsächliche Gebäudeanordnung aus dem übergebenen Spielstand.

Prüfaufrufe sind `tools/Test-Core.ps1`, `tools/Test-Presentation.ps1 -StrategicOnly`, `tools/Test-Presentation.ps1 -CargoRocketOnly`, `tools/Test-Presentation.ps1 -SessionUiOnly` und für die befestigte Kolonie `tools/Test-Presentation.ps1 -TankGateOnly -ReferenceSave <Kopie>`.

### TEST-077 – Frachtsicherheit

1. Einen Frachter mit zwölf Metall beladen und eine sichtbare feindliche Korvette zwischen Frachter und Zielhafen platzieren. Mit der Standardregel muss er außerhalb ihrer Waffenreichweite vorbeifliegen. Der Zielhafen erhält die zwölf Einheiten genau einmal und gibt die Reservierung frei.
2. Unter **Versorgung → Transport** im laufenden Auftrag **Auf Eskorte warten** wählen. Der Frachter bremst. Position, Ladung und reservierter Zielplatz bleiben beim Speichern und Laden erhalten. Ein nahe wartendes Kriegsschiff gibt den Kurs erst mit Eskortauftrag frei.
3. Einen zuvor aufgeklärten Feind aus dem Sensorbereich bewegen. Seine alte Sichtung darf einen Frachter auf der neuen Route nicht aufhalten. **Durchbruch riskieren** wählen und die bewaffnete Korvette passieren. Der Frachter kann Schaden nehmen und die verbliebene Ladung am Hafen abliefern.

Die Fahrt prüft `tools/Test-Core.ps1`. Das Transportmenü, die Wahl der Regel und den Raketentransfer im Windows-Spieler prüft `tools/Test-Presentation.ps1 -CargoRocketOnly`.

### TEST-078 – Raumgefecht und Playlist

1. Korvette und bewaffneten Gegner in Reichweite bringen und einen Angriff befehlen. Beide verändern Flughöhe und Position. Der Laser verbindet Mündung und Ziel. Bei einem Rückzug über die Waffenreichweite hinaus endet die Verfolgung.
2. Ein Torpedoschiff mit einer Rakete auf ein bewegliches Ziel feuern lassen. Nach dem Start muss die Munition verbraucht sein. Während des Fluges speichern und laden. Erst der Einschlag zieht einmalig Trefferpunkte ab. Kanone und Rakete zeigen eine leuchtende Partikelspur. Laser und Raketenstart klingen unterschiedlich.
3. Am Boden und im All eine Einheit zerstören. Beide zeigen einen kurzen Blitz mit radialen Funken und ausglühenden Partikeln in der Größe des örtlichen Modells.
4. Im Audioreiter die Situationsmusik ausschalten und einen Titel der Playlist wählen. Ein Gefecht darf die Wahl nicht unterbrechen. Der Folgetitel startet automatisch. Vom letzten Titel springt die Wiedergabe zum ersten. Nach dem Einschalten reagiert die Musik wieder auf die Spielsituation.

Prüfbefehle sind `tools/Test-Core.ps1`, `tools/Test-Presentation.ps1 -StrategicOnly` und `tools/Test-Presentation.ps1 -SessionUiOnly -Width 1024 -Height 720`.

### TEST-079 – Reparatur, Treffer und erkundete Gebiete

1. Einen Pionier ohne Bauteile neben einem beschädigten Fahrzeug auswählen und rechts auf das Fahrzeug klicken. Der Status erklärt den Materialbedarf. Über Rechtsklick am betriebsfähigen Militärdepot Bauteile aufnehmen, anschließend per Rechtsklick das Fahrzeug reparieren. Vier Bauteile reichen im beobachteten Fall von 15 auf 75 Strukturpunkte.
2. Boden- und Raumkanonen abfeuern. Beim Abschuss sinkt die Munition. Erst beim Kontakt mit dem Ziel sinken dessen Strukturpunkte. Während des Fluges speichern, laden und denselben Treffer prüfen. Ein aus der Schussbahn ausgewichenes Ziel bleibt unversehrt.
3. Nach dem Abzug des Aufklärers bleiben Einheiten im erkundeten Gebiet sichtbar. Ein fremdes Schiff außerhalb des erkundeten Raums verschwindet. Ein bekannter Planet bleibt auf seiner Bahn identifizierbar.
4. Das Terrain heranzoomen, drehen und verschieben. Die Nahansicht zeigt eine leichte perspektivische Tiefe. Die grünen und roten Zielpfeile enden entlang des projizierten Bogens.
5. Über und unter dem Stern sowie an einem Planeten vorbeifliegen. Die Flugvorschau folgt dem tatsächlichen räumlichen Ausweichbogen. Auf halber Strecke speichern, laden und bis zum Ziel auf der Systemebene fliegen.
6. Die Prüfkarte **Raumschlacht gegen den Computer** öffnen. Je Seite starten drei Kampfschiffe, eine Werft und insgesamt 1.000 Einheiten jedes Rohstoffs. Nach Laden eines Spielstands weiterlaufen lassen, bis die KI ein Schiff aus bezahlt gelieferten Ressourcen gebaut und ein Spielerschiff getroffen hat.
7. Ein eigenes mobiles Schiff an der Werft mit Schild nachrüsten. Fehlende Elektronik hält den Einbau auf. Während des Einbaus speichern und laden. Beim ersten Treffer sinkt der blaue Balken. Erst überschüssiger Schaden trifft die Hülle. Während der Feuerpause lädt der Schild wieder auf.

### TEST-080 – Angriffsziel, Flug an der Korona und Hafendienst

1. Im Sonnensystem ein Schiff auswählen und ein sichtbares Ziel außerhalb der Waffenreichweite angreifen. Die Flugvorschau zeigt den Anflug. Die rote Spitze liegt auf dem Zielmodell, auch während die Vorschau berechnet wird. Nach dem ersten Schuss verschwindet sie.
2. Zwei Schiffe von der Korona zum selben Punkt schicken. Beide Flugvorschauen und beide Schiffe erreichen ihre zugeordneten Stellplätze. Slot 1 bei Takt 482 liefert den Referenzfall mit den Schiffen 116 und 117.
3. Eine abgefeuerte Rakete verfolgen. Verliert sie das Ziel oder erschöpft sie ihre Flugstrecke, ist ihr Aufblitzen am letzten Flugort sichtbar. Das ausgewichene Schiff behält seine Hüllenpunkte. Bei einer Schiffszerstörung fliegen Trümmer mit dem letzten Flugimpuls weiter.
4. Eine Werftladung vom Verladen bis zur Ankunft verfolgen. Die Rakete fliegt direkt zum Empfänger. Den Rücktransport eines Landers ebenfalls verfolgen und die einmalige Gutschrift prüfen.
5. Ein beschädigtes Schiff nahe dem Hafensatelliten stationieren und einen freien Bauteilbestand bereitstellen. Nach vier Simulationssekunden sind bis zu sechs Hüllenpunkte wiederhergestellt und ein Bauteil ist verbraucht. Ist der Bestand erschöpft, endet die Reparatur.

### TEST-081 – Gemeinsamer Schiffsangriff und Raketenladungen

1. Korvette, Torpedoschiff und Frachter auswählen. Ein sichtbares gegnerisches Schiff mit Rechtsklick angreifen. Korvette und Torpedoschiff erhalten dieselbe Zielkennung und setzen ihre jeweiligen Waffen ein. Der Frachter behält seinen Auftrag. Dieselbe Auswahl über die Gegnerliste im Raumkampfmenü oder über das Kontextmenü befehligen.
2. Zwei bewaffnete Schiffe aus unterschiedlicher Entfernung angreifen lassen. Das nähere Schiff schießt zuerst. Speichern und laden. Das zweite Schiff erreicht seine Reichweite, schießt und gibt nach Zerstörung des Ziels den Auftrag frei.
3. An einer Werft 4 Nahrung, 20 Metall und 8 Bauteile in einen einzigen Flug laden. Bei einer Sprungladung von 120 Metall auf ein Schiff mit ausreichend Platz zuerst 100 und dann 20 verladen. Während des Transports speichern und laden. Nach der Übergabe müssen 120 Metall an Bord sein und alle Hafenreservierungen enden. Bei Abbruch vor dem Beladen bleiben alle 120 im Hafen frei verfügbar.

### TEST-082 – Automatische Flottenabwehr und Serienversorgung

1. Auf der Raumschlacht-Prüfkarte beide Formationen ohne Angriffsbefehl aufeinandertreffen lassen. Sechs Schiffe nehmen unabhängig Zielkontakt auf. Im Frieden enden die Gefechte. Auch nach dem Laden kehren die Verteidiger zu ihrem Ausgangspunkt zurück. Ein manuell umbefohlenes Schiff folgt seinem neuen Auftrag.
2. Im Fahrzeugwerk eine mobile Artillerie hinter einem Panzer einreihen. Die fehlenden Bauteile müssen während des Panzerbaus am Werk eintreffen. Der Folgeauftrag startet beim nächsten Produktionstakt, sobald Material und Besatzung vorhanden sind.
3. Eine Korvette, eine Eskortfregatte und ein Torpedoschiff bestellen. Bei ausreichendem Hafenbestand enthält der erste Flug 14 Nahrung, 64 Metall und 22 Bauteile. Die restlichen 16 Metall und 12 Bauteile sind während der Produktion mit der zweiten Rakete unterwegs. Die Werft verbraucht jeden Bausatz genau einmal.
4. Auf der Heimatwelt der Raumschlacht-Prüfkarte den Raumhafen anklicken. Fundament, Gebäude und Auswahlkontur teilen sich einen Mittelpunkt. Beim Raketenstart folgt die Längsachse der sichtbaren Flugstrecke und der Rauch tritt an der Düse aus. In der Systemansicht ein Rechteck um fliegende Schiffe und eine Orbitalwerft ziehen. Die Auswahl enthält ausschließlich bewegliche Schiffe.

### TEST-083 – Musikwechsel, Warenflug und Ausweichen

1. In der manuellen Playlist *MyVeryOwnDeadShip* wählen. An den Titelenden folgen *Transit im Sternenlicht*, *Abfangkurs*, *Unter Sperrfeuer* und wieder die Titelmusik. Bei 1024 × 720 und größter Schrift bleiben alle elf Titel erreichbar.
2. Situationsmusik einschalten. Ein beobachteter Kampf wechselt zum passenden Gefechtsthema. Nach der Ruhefrist kehrt die Musik zum Raumflug zurück. Am Ende des Raumflugstücks blendet die zweite Raumflugmusik ein.
3. Eine große gemischte Werftlieferung auf der Oberfläche beim Aufstieg beobachten und zur Systemansicht wechseln. Derselbe Träger mit vier Zusatztriebwerken bewegt sich dort sofort weiter. Mit 100 Einheiten dauert die reine Flugphase fünf Simulationssekunden. Ein Spielstand aus dem Flug liefert genau einmal.
4. Ein Torpedoschiff auf einen beweglichen Frachter feuern lassen. Ab dem nächsten Bewegungstakt weicht der Frachter seitlich und in der Höhe aus. Sein Auftrag bleibt erhalten. Nach Treffer oder Vorbeiflug endet das Manöver.

### TEST-084 – Koloniegründung, Schildkuppel, Kontrollgruppen und Frachtumschlag

1. In der Raumfahrt-Prüfkarte Khepri mit dem ausgerüsteten Kolonieschiff besiedeln. Das Kontrollzentrum, sein Fundament und seine Auswahlkontur gehören zur selben sichtbaren Wabe. Ein älterer Spielstand mit eindeutig zuordenbarer Gründung und freiem Bauplatz erhält denselben Mittelpunkt. Besatzung und Ladung bleiben erhalten.
2. Einen lokalen Schildgenerator in Betrieb nehmen. Seine durchscheinende Kuppel hat in jeder Richtung denselben Winkelradius um den Generator. An der Kartennaht gelten dieselben Treffer- und Landeregeln. Bei Stromausfall verschwindet die Kuppel.
3. Zwei Einheiten mit Strg + 1 gruppieren, eine davon mit Strg + 2 neu zuweisen. Die Zahl 1 wählt nur das verbliebene Mitglied. Die Zahl 2 wählt das versetzte Mitglied. In der Nahansicht und am gemeinsamen Fernmarker erscheint die Gruppennummer. Auf Boden und im All prüfen.
4. Einen Werftauftrag beliefern und Kristalle von einem Frachter zur Oberfläche zurückbringen. Beim Umschlag liegen die beiden Ladeluken aneinander, die Schotten öffnen sich, der Schub endet und die Kisten wechseln die Seite. Die neun zurückgebrachten Kristalle gehen einmal ins Hafenlager ein.

Prüfbefehle im Projektstamm sind `./tools/Test-Core.ps1`, `./tools/Test-Presentation.ps1 -StrategicOnly` und `./tools/Test-Presentation.ps1 -CargoRocketOnly`.

### TEST-085 – Versorgung unter Feuer

- **Grundlage** M22/P35, LOG-007, LOG-020 und die regulären Bau- und Missionsregeln.
- In der Missionsauswahl **Sonderszenario · Versorgung unter Feuer** öffnen. Das Briefing benennt das Bauziel und zeigt die frei verfügbaren Bauteile in Aster, den Lagerbestand in Nereid und etwaige Verluste. Einen Transport im vorhandenen Versorgungsmenü auslösen, sobald die Werkstatt fünf Bauteile bereitgestellt hat.
- Einen Durchgang mit Umweg und einen mit Eskortauftrag gewinnen. Der Umweg zeigt die Umfahrung des aufgeklärten Sperrpostens. Bei der anderen Fahrt wartet der Frachter zunächst auf seine Eskorte. Erst nach erfolgter Entladung, Bodentransport und Bauabschluss gewinnt die Mission.
- Während des beladenen Flugs und während des Andockens am Frachter speichern und laden. Der Fortschritt im Umladen bleibt erhalten. Der Neubau verbraucht die fünf gelieferten Bauteile.
- Einen vorgeschädigten Frachter beim direkten Durchbruch durch tatsächliche KI-Treffer verlieren. Seine Ladung fehlt auf der Baustelle und der reservierte Lagerplatz wird frei. Einen Ersatzfrachter regulär bauen und den Hafen mit der Ersatzlieferung fertigstellen.

Prüfbefehle sind `./tools/Test-Core.ps1`, `./tools/Unity.ps1 -Action Build` und `./tools/Test-Presentation.ps1 -CampaignOnly`.

### TEST-088 – Koloniegründung auf dem Erdmond

- In der Sonnensystem-Prüfkarte ein vollständig ausgerüstetes Kolonieschiff im Orbit des Erdmonds auswählen. Kolonie gründen erscheint als primärer Befehl.
- Anschließend direkt den Mond auswählen. Das Schiff wird automatisch für den Gründungsbefehl verwendet. Bei unvollständiger Besatzung bleibt die Aktion gesperrt.
- Die Aktion ausführen und einen tatsächlichen Simulationsschritt verarbeiten. Der Mond verfügt über ein Kommandozentrum mit zwölf Bewohnern, das Kolonieschiff wird verbraucht.
- Der isolierte Windows-Spielertest `./tools/Test-Presentation.ps1 -ColonizationOnly` kann optional mit `-ReferenceSave` eine Kopie einer realen Sonnensystempartie prüfen.

### TEST-087 – Stabile Oberflächenschatten

- In der Terrainansicht erzeugt ein unselektiertes Einzelgebäude bei drei unterschiedlichen Zoomstufen sichtbare Sonnenschatten. Deren tatsächlicher Beitrag zum gerenderten Bild wird durch den Vergleich mit deaktivierten Gebäudeschatten gemessen.
- Nach einer Kameradrehung bleiben die Gebäudeschatten sichtbar. Der Auswahlrahmen wirft keinen Schatten, die sichtbare Modellbegrenzung bleibt bei der Auswahl erhalten.
- In der weiten Übersicht empfängt das Relief weiterhin Objektschatten. Die großflächigen Streifen durch die Eigenabschattung des Globus entfallen.
- Windows-Abnahme `./tools/Test-Presentation.ps1 -ShadowsOnly`.

### TEST-086 – Bodenphysik und Geländeobjekte

- Schwere Kettenfahrzeuge fahren auf der Kugel über einen Baumstamm. Der gefällte Baum ist dauerhaft durchfahrbar. Mehrere Baumkontakte auf einem durchgehenden Kettenfahrzeugpfad dürfen weder die aktive Route ersetzen noch die Fahrt anhalten. Rad- und Kettenkontakte heben sich beim Überfahren liegender Stämme einzeln an. Leichtere Fahrzeuge umgehen stehende Baumstämme.
- Ein bewegliches Fahrzeug berührt einen losen Stein. Der Stein wird in Fahrtrichtung verschoben. Bei Beschuss wird das Hindernis geräumt. Die Bewegung muss auch in der unsichtbaren Simulation gelten und die Position bleibt nach dem Laden erhalten.
- Ein Kampfpanzer beschießt einen sichtbaren natürlichen Felsen. Erst tatsächliche Treffer räumen den Felsen. Der Panzer darf die Fläche anschließend regulär anfahren.
- Der Windows-Spieler zeigt einen dynamischen PhysX-Fahrzeugkörper in der Nahansicht, die Position auf der Oberfläche bleibt an den simulierten Fahrweg gebunden. Beim Pausieren endet die Physik. Die Prüfläufe verwenden `./tools/Test-Core.ps1` und `./tools/Test-Presentation.ps1 -GroundPhysicsOnly`.
- Zwei entgegenkommende Transporter mit gespeichertem seitlichem Versatz an einer engen Kurve nehmen ihre Fahrt wieder auf, halten den Fahrzeugabstand ein und erreichen beide ihre Ziele. Zwei bereits produzierte Fahrzeuge vor einer frei platzierten Fabrik verhindern keine weitere Ausfahrt, wenn ein tatsächlich erreichbares Gridfeld frei ist.
