# Technische Architektur für die Umsetzung

Die Umsetzung verwendet Unity und C#. Der Simulationskern bleibt von UnityEngine unabhängig; Darstellung, Eingabe und Plattformzugriffe werden über Unity angebunden. Die konkrete Editorinstallation und ihre Laufzeitnachweise werden in [M0](IMPLEMENTATION_PLAN.md) nach dem [Entscheidungsstand](DECISIONS.md) festgehalten. Die folgenden Regeln beschreiben das Zielverhalten; ihr Vorhandensein im Dokument ist noch kein Implementierungsnachweis.

## Verkehr, direkte Befehle und Planetenfokus in 1.0.18

**ARCH-017:** Routenplanung, physische Bewegungsfreigabe und kooperatives Platzmachen liegen im Unity-unabhängigen Core. `SimulationGroundTraffic` prüft Körper und durchlaufene Tickstrecken gemeinsam für Truppen, Kuriere und Baufahrzeuge; `SimulationSpaceTraffic` verwendet relative Tickbewegung und reservierte Ankunftsplätze. Ein freier Endpunkt allein genügt nicht. Temporäres Ausweichen behält den ursprünglichen Auftrag und die physische Fracht. Planung verwendet erlaubtes Wissen; die abschließende physische Prüfung darf weder verdeckte Körper durchfahren noch deren private Zustände an KI oder Darstellung weitergeben. Kein ORCA/RVO2-/NavMesh-Paket wird dadurch eingeführt.

`GroundTrafficState` speichert Dock-/Ausweichzustand, Anforderer, Wartezeit, Anfang, Ziel und Fortschritt. Schiffe speichern Ankunftsanker/-offset, Wartezeit und ein befristetes Ausweichziel samt Anforderer. Schema 13 sichert diese Fortsetzung. Interne Listen der innerhalb eines Ticks durchlaufenen Strecken werden am nächsten Tick aus dem gespeicherten Zustand erneuert. Belegte Spawn-, Entlade- und Hafenplätze warten über die bestehenden Produktions-/Transferzustände; Bestände werden nicht ersatzweise neu erzeugt.

`PrototypeDirectOrders` bestimmt aus sichtbarer Auswahl und Ziel den Cursor und den direkten Rechtsklickauftrag. Die bestehenden Befehlsadapter übernehmen Besitz-, Sicht-, Kriegs- und Zielprüfung im Core. Strg-Kontextmenü und Kameraziehen sind getrennte Gesten. `UnitSelectionGeometry` projiziert die Grenzen der echten sichtbaren Modellteile. `PreviewWorldPointer` dient nur dem isolierten Rendernachweis und verändert keinen globalen Mauszeiger.

`PrototypePlanetFocus` hält das Fokusziel ausschließlich in Runtime, liest jeden Frame die gemeinsame Keplerposition und aktualisiert die Kamera. Die 0,9-Sekunden-Systemfahrt und der bestehende atmosphärische Rückflug bleiben getrennte Darstellungsabläufe. Manuelle Kameraaktionen lösen die Verfolgung. `CelestialSurface` verwendet überlappende Längengradabtastungen und korrigierte Texturableitungen gegen die Atlas-/Mip-Naht; die Bilddateien bleiben unverändert. Beide Erweiterungen benötigen noch den neuen Unity-/Bildnachweis. Gezielte Core-Nachweise: 11 neue plus 11 bestehende Raumtests und 7 neue Bodentests; vollständige Suite und finaler Build stehen aus.

## Planetenumgebungen ab 1.0.13

`PlanetState.Kind` enthält den gespeicherten `PlanetKind`. `PlanetEnvironment` bündelt Typbezeichnungen, Referenzradien, Albedo, einfache Klimarichtwerte, Rotation und erlaubte Bodeninfrastruktur. Der gemeinsame Core erzeugt neue 28×22-Karten; `OceanHeight` verbindet das kontinuierliche Küstenrelief mit gesperrten Wasserzellen. Neue Wüsten-, Ozean- und Gaswelten ergänzen das reguläre System. Der KI wird der Typ nur zusammen mit einer bekannten Welt übergeben.

Gas-Lieferwege verwenden benachbarte Hexsegmente in freien Luftkorridoren. `ShipmentState`, reservierte Mengen, Hin-/Rückflug und Bergung bleiben dieselbe Implementierung. `SaveCodec` verweigert Straßen, Bodenlagerstätten und unzulässige Gebäude auf Gaswelten. Schema 10 ordnet alten Welten ausschließlich feste Bodentypen zu und vergrößert alte Karten nicht. `PlanetEnvironmentFixture` ist eine getrennte, ausdrücklich bezeichnete Prüfkarte.

`PrototypeBiomes` und die beiden neuen Atlanten zeichnen Oberflächen passend zum Typ. Der tatsächliche Relief-MeshRenderer liegt auf Ebene 0; Ebene 29 bleibt ausschließlich Weltraumhintergrund. Bei Gaswelten dient ein unsichtbares Höhenfeld der Auswahl von Luftbauplätzen; sichtbare Wolken liegen darunter, Basen besitzen Stabilisierungstriebwerke und Transportmodelle keine Räder. Das gemeinsame Kameragestenmodell löst Weltbefehle erst nach einem kurzen Rechtsklick aus. [Recherche und Nachweise](PLANETENTYPEN_NACHWEIS.md).

## Keplerbahnen und räumlicher Hintergrund ab 1.0.12

`OrbitalMotion` löst die Keplergleichung in Radiant und liefert die autoritative Position relativ zum Bezugskörper. `GetOrbitPosition` addiert bei Monden die aktuelle Elternposition. Die Renderlinie verwendet denselben Bahnrechner; Schiffe, Sensoren, KI und Logistik verwenden weiterhin die gemeinsame Position. `OrbitRadius` bezeichnet die große Halbachse, `OrbitPhase` die mittlere Anomalie zur Epoche null. `OrbitEccentricity` und `OrbitPeriapsis` ergänzen Savegame-Schema 9; `SaveOrbits` korrigiert beim Laden alter Kreise die Phase zur aktuellen Zeit, ohne Schiffe, Waren oder Aufträge umzusetzen. Validierung begrenzt Exzentrizität auf 0–0,6 und prüft die Periodenrelation.

Ab 1.0.47 speichert `OrbitSemiMajorAxisKm` die physische große Halbachse. `OrbitalMotion.PeriodFor` berechnet die Umlaufzeit aus dieser Länge, beiden Gravitationsparametern und der gemeinsamen astronomischen Uhr. `OrbitPositionAt` liefert Kartenkoordinaten für Befehle, Zielverfolgung und Sensoren. `PhysicalOrbitPositionKmAt` verwendet dieselbe Keplerphase und addiert die relativen Positionen in Kilometern für Sonnenrichtung und Mondphase. So kann die Systemkarte lokale Mondbahnen für die Auswahl vergrößern. Speicherformat 21 übernimmt die Bahnstellungen beim Laden auch für das verbundene Sprungsystem.

`PrototypeOrbitCamera` trennt Rechtsklick und Kameraziehen. Kamerafokus und Hintergrund sind ausschließlich Darstellung. `PrototypeStarfield` rendert 12.000 feste Sternpositionen in einem gemeinsamen Mesh über eine perspektivische Kamera auf Layer 29 vor der orthografischen Spielkamera. Eine große Innenkugel trägt den sternfreien Nebel. Beide Kameras teilen Blickrichtung, Position und Viewport, aber nur die Hintergrundkamera verwendet die tatsächliche perspektivische Tiefenparallaxe. RenderTexture-Prüfungen rendern beide Kameras in derselben Reihenfolge. Porträts bleiben auf Layer 30 getrennt. [KAMERA_ORBIT_NACHWEIS](KAMERA_ORBIT_NACHWEIS.md).

## M7: Vertrags- und Zielzustand

Produktversion 1.0.8 erweitert den gemeinsamen Kern um DiplomacyState, SimulationDiplomacy, SimulationTreatyLogistics und SimulationVictory. AiDiplomacy erhält ausschließlich abgetrennte eigene Beobachtungen, öffentliche Beziehungen und berechtigte Vertragskopien. Alle diplomatischen Absichten laufen über Enqueue/SimCommand; Vertragsbedingungen werden beim Einreihen kopiert und bei Annahme erneut validiert. Händler verwenden bestehende Frachtreservierungen, Transportwege und Hafenleistung; Lager bleiben getrennt.

Der Tick verarbeitet Befehle, Fristen und Ausscheiden vor Wirtschaft/Transport/Kampf. Nach Besetzung und Kooperation werden Ausscheiden und zuletzt Torbedingungen ausgewertet. So verhindert eine im letzten Tick geänderte Kontrolle, Versorgung oder Mitgliedschaft einen ungültigen Sieg. Exklusive Schiffsbeiträge und lokale Räumungskontingente sind gespeicherter Zustand. Spieler-Darstellung liegt ausschließlich in PrototypeDiplomacy. Format 8 und SaveDiplomacy prüfen Zustands-/Rechtematrix, Zustimmungen, Liefermengen, Zusagen, Fristen und Zielteilnehmer. [M7_NACHWEIS](M7_NACHWEIS.md) dokumentiert Prüfstand und offene Praxisabnahme.

## Projektaufteilung und erster Prototyp

Die erste Umsetzung trennt `Assets/PlanetOne/Core` für reine C#-Simulation, `Assets/PlanetOne/Runtime` für Unity-Darstellung und Bedienung, `Assets/PlanetOne/Editor` für Projektvorbereitung und Buildwerkzeuge sowie `Assets/PlanetOne/Scenes` für die startbare Szene. Unabhängige Kernprüfungen liegen unter `Tests/Core`. Assemblygrenzen verhindern einen versehentlichen UnityEngine-Zugriff aus dem Kern.

Ein Unity-Laufzeitcontroller besitzt die einzige aktive Simulation. Sonnensystem und Oberfläche wechseln lediglich ihre Darstellung. Seit 1.0.10 zeigt die dreh-/neigbare orthografische Kamera räumliche Modelle und ein durchgehendes Relief. Der Built-in-Renderer verwendet beleuchtete Materialshader, transparente Kuppeln und Schatten; der Weltraumhintergrund bleibt unbeleuchtet. MeshCollider-Auswahl, geländefolgende Straßen und Modelltransformationen liegen ausschließlich in Runtime. Der Unity-unabhängige Core behält taktische Ebenen und Hexkoordinaten; Höhe begründet keine zusätzliche Simulation oder unangekündigte Spielregel.

Der erste vertikale Prototyp kombiniert das Fundament von P01–P05 mit dem Darstellungs- und Orbitanteil von P08. Die vorgezogene Ansicht macht P08 noch nicht vollständig: Schiffsbau, Koloniegründung und deren Nachweise folgen weiterhin im vorgesehenen Paket. Ebenso gelten Transporte auf lokalen Wegen nicht als Nachweis interplanetarer Frachter.

Implementierungsstand M1/M2, Produktversion 1.0.1: `GameSimulation` verarbeitet Zeit, Berechtigungen, Befehle und Wege; die Teildateien `SimulationEconomy.cs` und `SimulationLogistics.cs` betreiben Bevölkerung, Produktion, Bau sowie physische Transporte. `Definitions.cs` enthält Kosten, Zeiten und Kapazitäten, `SimulationState.cs` den gespeicherten Zustand und `SaveCodec.cs` dessen Prüfung und Migration. Die Wirtschaft verwendet zwei Bauplätze pro Kolonie, priorisierte Energie-/Arbeitskräftevergabe und lokale Eingangs-, Ausgangs- und Rücknahmereservierungen. 28 Core-Verhaltenstests, der Unity-Windows-Build und 58 programmatische Prüfbedingungen im sichtbaren Player sind bestanden; vier Renderbilder wurden visuell kontrolliert. Die vollständige manuelle Mausbedienungsabnahme der erweiterten Wirtschaft ist eine gesonderte, noch offene Prüfung.

Ergänzung M3, Produktversion 1.0.2: `MilitaryState.cs` enthält serialisierbare Verbände, Sichtungen und Szenario-Torrechte sowie zentrale Einheiten-/Turmdefinitionen. `SimulationMilitary.cs` ergänzt den gemeinsamen Tick und Befehlspfad um Rekrutierung, Bodenwege, Sicht, Gefecht, Reparatur und Versorgung. `SaveMilitary.cs` prüft Speicherformat 3 und übernimmt V2; V1 durchläuft weiterhin seine bestehende Migration. `PrototypeMilitary.cs` ist ausschließlich Darstellung/Eingabe, die gekennzeichnete `MilitaryFixture` ausschließlich Testaufbau. 43 Core-Tests und die Laufzeitnachweise stehen in [M3_NACHWEIS](M3_NACHWEIS.md). Die schnelle Rahmenauswahl verwendet die Positionen einzelner Unity-Mausereignisse, damit Down/Up innerhalb eines Renderframes nicht verloren gehen.

Ergänzung M4, Produktversion 1.0.3: `SpaceState.cs` definiert Schiffe, Frachten, Hafenregeln, Forschungsgraph und Sichtungen. `SimulationSpace.cs` erweitert denselben Befehlspfad und festen Tick; `SaveSpace.cs` prüft Format 4 einschließlich gemeinsamer lokaler/raumbezogener Reservierungen. `PrototypeSpace.cs` stellt Flotte, Forschung und Logistik dar. Die explizite `SpaceFixture` entwickelt ihre Demonstration aus regulärem Startzustand durch bezahlte Befehle. Nachweise in [M4_NACHWEIS](M4_NACHWEIS.md).

## Visuelle Leitlinien

Der vom Nutzer gewünschte minimalistische Stil verwendet dunkle Hintergründe, zurückhaltende Geländeoberflächen und klare Silhouetten. Gebäude erhalten wenige charakteristische Formen; Auswahl, Baufortschritt, fehlende Versorgung und laufende Produktion bleiben deutlich unterscheidbar. Akzentfarben unterstützen Text, Symbole und Form statt sie zu ersetzen.

Umlaufbahnen, Bauvorschau, Lieferbewegungen und Reichweiten sind funktionale Darstellungen. HUD-Bereiche zeigen nur die zum aktuellen Ort oder Auftrag benötigten Informationen. Effekte, Texturen und zusätzliche Grafikpakete sind kein Abschlusskriterium des ersten Prototyps. Sichtprüfung umfasst Lesbarkeit bei der vereinbarten Auflösung und verständliche Rückmeldungen bei ungültiger Platzierung.

## Grundsätze

- **ARCH-001:** Es gibt einen autoritativen Spielzustand und eine gemeinsame Simulationszeit für alle Systeme, Planeten, Transporte, Gefechte und Fraktionen.
- **ARCH-002:** Darstellung und Eingabe lesen abgeleitete Ansichten und erzeugen Befehle. Sie verändern Inventare, Trefferpunkte oder Besitz nicht direkt.
- **ARCH-003:** KI und Spieler verwenden denselben Befehlspfad einschließlich Besitz-, Ressourcen-, Sicht- und Vertragsprüfung.
- **ARCH-004:** Ein Ansichtswechsel lädt Darstellung nach Bedarf, erhält aber die Simulation aller betroffenen Orte. Ausgeblendete Kämpfe werden nach denselben Regeln berechnet.
- **ARCH-005:** Daten und Logik werden ausreichend getrennt, um zentrale Regeln ohne Renderfenster prüfen zu können. Die Architektur verlangt keinen späteren kostenlosen Enginewechsel und kein selbst entwickeltes universelles Framework.

## Oberflächengeometrie ab 1.0.6

`HexGrid` im Unity-unabhängigen Core definiert das odd-r-Wabenraster. Ganzzahlige Adressen sind Spalte/Zeile; benachbarte Mittelpunkte haben Abstand eins. Kontinuierliche Bodenpositionen interpolieren den Zeilenversatz zwischen Nachbarzentren. Rendering, Kamera-Picking, Straßen- und Truppenwege, Sicht, Reichweite, Deckung und Landezonen nutzen dieselbe Geometrie. Raumpositionen behalten ihre kartesische Bedeutung. Speicherformat 6 übernimmt die bisherigen Feldadressen und Wege ohne Änderung an Ressourcen oder Identitäten; Details: [HEXRASTER_NACHWEIS](HEXRASTER_NACHWEIS.md).

## KI-Grenze ab 1.0.7

Die Simulationsseite erstellt mit ObserveForAi kopierte, sichtgefilterte AiObservation-Daten. AiPlanner besitzt keinen Zugriff auf Simulation, Weltzustand oder fremde interne Bestände. Eigene Operations- und Wissensdaten werden getrennt in AiState gespeichert. Ergebnisse sind einzelne AiIntent-Befehle, die TickAi am Ende eines regulären Takts über Enqueue einreiht; Ausführung erfolgt im folgenden Takt durch dieselbe Validierung wie beim Spieler. Kamera und Bildrate planen keine KI.

Speicherformat 7 ergänzt KI-Zustand, Operationsphasen, exklusive Zuweisungen, Kontakte und Entscheidungshistorie. Alte Spielstände erhalten keine automatisch aktivierte KI. Private KI-Meldungen werden nicht in die Spielermeldung übernommen. Details und Abgrenzung öffentlicher Geografie: [M6_NACHWEIS](M6_NACHWEIS.md).

## Systemgrenzen

| Modul | Verantwortlich für | Darf nicht selbst bestimmen |
|---|---|---|
| Simulation | Takt, stabile IDs, Befehlsreihenfolge, Zufallszustand und Ereignisse | Rendering oder Eingabegeräte |
| World | Himmelskörper, Orbits, Oberflächen, Navigation und räumliche Abfragen | Waren aus dem Nichts oder diplomatische Ausnahmen |
| Economy | Lager, Reserven, Rezepte, Arbeitskräfte, Energie und Bauaufträge | Frachterbewegung oder physische Fernübertragung |
| Logistics | Lieferbedarf, Transportreservierung, Beladung, Wege und Entladung | Globale Verfügbarkeit lokaler Vorräte |
| Research | Projektvoraussetzungen, lokale Versuchsmaterialien, Fortschritt und Freischaltungen | Geschenkte Ressourcen oder direkte Gebäudespawns |
| Combat | Sichtbare Ziele, Reichweite, Schaden, Munition, Reparatur und Zerstörung | Planetare Besitzwechsel allein durch einen Treffer |
| Invasion | Truppenverladung, Landung, Brückenkopf, Versorgung, Besetzung und Evakuierung | Kostenlose Truppenwellen |
| Diplomacy | Beziehungen, Vertragsrechte, Koalitionen und gemeinsame Zusagen | Direkte Kontrolle sämtlicher verbündeter Einheiten |
| AI | Wahrnehmung, Prioritäten, Produktions- und Operationspläne, Befehle | Ungefilterter Zugriff auf gegnerischen Zustand |
| Objectives | Projektlieferungen, Aktivierung, Siegergruppe, Kapitulation und Niederlage | Verdeckte Sonderbedingungen aus dem UI |
| Persistence | Versionierte Zustandsabbilder und Wiederherstellung | Verweis auf kurzlebige Renderobjekte als Spielidentität |
| Presentation | Kameras, Auswahl, HUD, Karten, Warnungen und Effekte | Eigene parallele Berechnung autoritativer Treffer oder Ressourcen |
| Platform | Speicherort, Geräteinput, Audio, Dateizugriff und Exportanbindung | Abweichende Kernregeln je Plattform |

Ein Modul ist eine fachliche Zuständigkeit; daraus folgen nicht zwingend separate Prozesse, Pakete oder Projekte. Mit der kleinsten übersichtlichen Struktur beginnen. Laufzeit-Plugins, verteilte Dienste und Netzwerkarchitektur sind nicht Bestandteil des Grundgerüsts.

## Daten und Entitäten

**ARCH-006:** Unveränderliche Definitionen und veränderlicher Zustand sind getrennt. Definitionen besitzen stabile IDs für Güter, Rezepte, Gebäude, Schiffe, Bodeneinheiten, Waffen, Forschung und Szenarien. Kosten und Zeiten sind Konfiguration, keine Kopien in UI und KI.

| Zustand | Mindestens benötigte Informationen |
|---|---|
| GameState | Formatversion, Szenario- und Definitionsversion, Tick, Seed und Zufallszustände, nächster ID-Wert, Fraktionen und Orte |
| Faction | ID, eigene Forschung, Projekte, diplomatische Beziehungen, persönliches Wissen und KI-Zustand falls vorhanden |
| CelestialBody | ID, System, Typ, übergeordneter Körper, Orbitparameter, optionale Oberfläche und Koloniezugehörigkeit |
| Surface | Terrain, Höhen-/Deckungsdaten, Navigationshindernisse, Gebäude, Bezirke, lokale Sicht und Landezonen |
| Inventory | Ort/Entität, Kapazität, physische Menge je Gut, ausgehende Reservierungen und reservierter Zielraum |
| ProductionJob | Rezept, lokale Inputreservierung, bereits verbrauchter Input, Fortschritt, Outputziel und Blockiergrund |
| Unit | stabile ID, Eigentümer, Typ, Lebenspunkte, Ausrüstung, Munition, Befehl, Lebenszyklus, Ort und gegebenenfalls CarrierId |
| Building | stabile ID, Eigentümer, Standort, Baufortschritt, Lebenspunkte, Energie-/Personalbelegung und Funktion |
| TransportJob | Quelle, Ziel, Frachtmanifest, Reservierungen, zugewiesener Träger, Zustand und Abbruchgrund |
| Operation | Ziel, beteiligte Fraktionen, vorgesehener Eigentümer eroberter Orte, reservierte Kräfte und Zustandsfortschritt |
| Treaty | Parteien, explizite Rechte/Pflichten, Geltungsorte, Status, Fristen, Zusagen und dokumentierte Verletzungen |
| VictoryProject | Eigentümer/Koalition, gelieferte Komponenten, Aktivierungsstatus, festgehaltene Mitgliedschaft und Fortschritt |

Eigene Güterbestände sind vollständig lesbar. Gegnermengen, Ziele und Produktionsschlangen werden nicht dadurch öffentlich, dass dieselbe Datenstruktur in der Simulation existiert.

### Ortsmodell

**ARCH-007:** Eine aktive Einheit besitzt genau einen Ort vom Typ `Space`, `Surface`, `Transfer` oder `Embarked`. `Transfer` beschreibt insbesondere den sichtbaren Abstieg oder Aufstieg eines Transporters. Ein Ortswechsel erhält ID, Eigentümer, Schäden, Munition und Befehlsfortsetzung. Geladene Einheiten existieren nicht zusätzlich auf der Oberfläche.

Der Lebenszyklus wird getrennt geführt: `Active`, `Destroyed`, `Consumed` oder `Retired`. Ein bei Koloniegründung verbrauchtes Schiff ist `Consumed`, ein beim Fraktionsausscheiden außer Dienst gestelltes Schiff `Retired`. Entfernte Einheiten nehmen nicht mehr an Ortsabfragen oder Befehlen teil; ihre IDs werden nicht neu vergeben und ihr Abgangsgrund bleibt für Integritätsprüfung und Spielstand eindeutig.

Ein Raumfrachter besitzt einen Systemort und ein Frachtmanifest. Ein Landungstransporter kann Güter und Einheiten gemäß Kapazitätsdefinition tragen. Ein Kolonisationsschiff enthält deklarierte Startausrüstung und Besatzung; bei Gründung wird es genau einmal verbraucht und in den Kolonieanfangszustand überführt.

Der Raumhafen besitzt einen Oberflächenstandort und einen zugehörigen Orbitzugang. Güterwechsel zwischen beiden Seiten erfordern einen Transferauftrag, Transferzeit und freie Kapazität. Für die erste Umsetzung darf der lokale Shuttleflug abstrahiert dargestellt werden; Waren müssen währenddessen weiter einem benannten Transportzustand zugeordnet sein.

## Befehle und Ereignisse

**ARCH-008:** Ein Befehl enthält `commandId`, `issuerFactionId`, gewünschte Ausführungsreihenfolge, Befehlstyp, Entitätsreferenzen und Nutzdaten. Namen dienen als Schema, nicht als Sprachfestlegung.

Beispiele: `PlaceBuilding`, `QueueProduction`, `AssignRoute`, `MoveUnits`, `AttackTarget`, `EmbarkUnits`, `BeginLanding`, `CaptureBuilding`, `ProposeTreaty`, `CommitOperation`, `StartResearch`, `ActivateVictoryProject`.

Bei Verarbeitung prüft die Simulation:

1. Existieren Auftraggeber und referenzierte Entitäten noch?
2. Ist der Auftraggeber zum Steuern oder Beantragen berechtigt?
3. Erlauben aktuelle Sicht und Kenntnis die konkrete Zielauswahl?
4. Erlauben Vertrag, Ort, Phase und Technologie die Aktion?
5. Sind Kapazität, Material und mögliche Reservierungen konsistent?

Unzulässige Befehle liefern einen stabilen Grundcode, etwa `InsufficientStock`, `NoLandingRights`, `TargetNotVisible` oder `DestinationUnavailable`. UI und KI reagieren auf denselben Grund. Eine erfolgreiche Validierung ist keine Garantie, dass ein späterer Flug nicht durch einen Angriff unterbrochen wird.

**ARCH-009:** Wiederholung derselben commandId darf keinen zweiten Ressourcenverbrauch oder Spawn auslösen. Sichtbezogene Angriffe auf veraltete Positionen sind als Angriff auf einen Ort zu kennzeichnen; sie dürfen unsichtbare bewegte Ziele nicht weiter verfolgen.

Ereignisse wie `ShipmentArrived`, `LandingDetected`, `SupplyInterrupted`, `TreatyBroken` und `ColonyCaptured` enthalten Tick, Beteiligte und Ort. Ereignisse werden vor Anzeige nach Wissen gefiltert. Debugprotokolle dürfen umfassender sein, sind aber kein Informationskanal für die KI.

Im vorhandenen M1/M2-Kern sind `PlaceBuilding`, `PlaceRoad`, `RemoveRoad`, `CancelConstruction`, `DemolishBuilding`, `SetBuildingEnabled`, `SetBuildingPriority`, `SetPaused` und `SetTimeScale` implementiert. Eingereihte Bau-/Betriebsbefehle werden kopiert und am Tickbeginn erneut geprüft. Nur die Spielerfraktion darf Pause und Tempo unmittelbar steuern. `CommandResult` liefert Erfolg, Grundcode, Befehl und Tick; `SimulationEvent` zusätzlich Fraktion, Ort und Entität. Jeweils die letzten 128 Einträge bleiben im Zustand. Fraktionen und paarweise Szenariobeziehungen `Peace`/`War` sind gespeichert; KI-Wahrnehmung und verhandelte Verträge sind noch nicht umgesetzt.

## Zeit und Reihenfolge

**ARCH-010:** Die Simulation verwendet feste Zeitschritte; Rendering interpoliert zwischen Ergebnissen. Ein Startwert von 20 Simulationsschritten pro Sekunde ist eine zu messende Arbeitsannahme, keine feste Produktanforderung.

Ein dokumentierter Tick besitzt eine stabile Reihenfolge:

1. Befehle übernehmen und validieren; Fristen und Vertragsänderungen anwenden.
2. Orbitpositionen und planetenrelative Bezugspunkte fortschreiben.
3. Energie, Arbeitszuweisung, Produktion, Bau und vorhandenen Nachschub fortschreiben.
4. Wege, Bewegung, physische Transporte und atomare Übergaben ausführen.
5. Sicht und Sensorwissen aktualisieren.
6. Zielwahl, Feuer, Schaden, Reparatur und Zerstörung verarbeiten.
7. Landungs-/Besetzungsfortschritt, Forschung und Missionsziele aktualisieren.
8. Sichtgefilterte Ereignisse und Lesemodelle veröffentlichen; KI plant Befehle für folgende Ticks.

Innerhalb eines Schritts muss die Iterationsreihenfolge stabil sein. Ein zerstörter Träger darf danach weder entladen noch erobern. Ziel- und Koalitionsänderungen im Tick müssen vor einer Siegfeststellung berücksichtigt werden.

Taktische Pause hält alle gameplayrelevanten Takte an, einschließlich Forschung, KI-Handlungen und Diplomatiefristen. Befehle werden währenddessen als Vorschau eingereiht und beim Fortsetzen erneut validiert. UI-Animationen dürfen weiterlaufen. Es entstehen durch Pausieren keine Produktions- oder Informationsvorteile für die KI.

Reproduzierbarkeit gilt zunächst für dieselbe Spiel-/Definitionsversion auf derselben unterstützten Laufzeit. Plattformübergreifende Bitidentität oder Netzwerk-Lockstep werden nicht vorausgesetzt. Zufallsquellen und ihre Zustände müssen dennoch kontrollierbar und speicherbar sein.

## Ressourcenintegrität und Logistik

**ARCH-011:** Physischer Bestand, Reservierung und erwartete Lieferung sind unterschiedliche Werte. Eine ausgehende Reservierung verringert die verfügbare Menge, aber verschiebt noch keine Ware. Eine erwartete Lieferung darf nicht lokal verarbeitet werden.

`lokal verfügbar = physischer Bestand - feste noch nicht verbrauchte Reservierungen`, mindestens null. `exportierbar = lokal verfügbar - geschützte Exportreserve`, ebenfalls mindestens null. Eine Exportreserve bleibt für örtliche Nahrung, Reparatur und Wiederaufbau nutzbar. Zweckgebundene Materialzusagen werden als explizite Reservierungen geführt. Zielkapazität berücksichtigt eingehende Reservierungen, ohne deren Inhalt als vorhandene Ware auszugeben.

Ein Transport durchläuft `Requested -> Reserved -> Loading -> InTransit -> Unloading -> Completed`. Er kann in `Waiting`, `Rerouting`, `Cancelled` oder `Lost` übergehen. `Loading` und `Unloading` besitzen Dauer und nachverfolgbare Mengen; jedes Teilpaket wird atomar zwischen genau zwei Inventaren verschoben.

Die lokale Umsetzung verwendet `DeliveryOrder` für vorgemerkte Lieferungen und `ShipmentState` mit `Loading`, `InTransit`, `Unloading`, `Returning` oder `Recovering`. `RouteBlocked` hält einen unterbrochenen Transport mitsamt Ladung an; ein verfügbarer Umweg erhält seine aktuelle Position. `ReservedReturnSpace` sichert ab Beladung den Rücknahmeplatz der Quelle, bis die tatsächliche Entladung ihn freigibt oder ein Abbruch ihn in eine Eingangsreservierung überführt. So können vier gleichzeitig zurückkehrende beladene Kuriere die Kolonie nicht allein wegen einer inzwischen vollgelaufenen Quelle blockieren. Militärischer Verlust und interplanetare Transfers sind noch nicht Teil dieser Implementierung.

- Quelle, Zielkapazität und Träger werden konsistent reserviert. Ein Fehler darf keine Teilreservierung dauerhaft verwaisen lassen.
- Vor Beladung abgebrochene Aufträge geben die Reservierung frei; Material verbleibt in der Quelle.
- Nach Beladung bleibt Material im Träger, bis es tatsächlich entladen, zerstört oder gesondert geborgen wird. Abbruch erzeugt keine Erstattung am Ursprungsort.
- Bei Verlust wird nur tatsächlich geladene Ware als Verlust gebucht; Reservierungen werden bereinigt.
- Ein erobertes Ziel löst Neubewertung von Eigentum, Handelsrechten und Lieferung aus. Fracht wird nicht automatisch an den neuen Feind verschenkt.
- Periodische Integritätsprüfungen erkennen negative Bestände, Überbuchung, doppelte UnitIds und verwaiste Reservierungen.

Die Verlustbilanz des Systems enthält auch die noch ungeborgene Wrackladung. Das zerstörte Schiff behält Position und Kennung. Sein separates Wrackmanifest enthält ausschließlich erhaltene Frachtcontainer. Ein Bergungsauftrag reserviert über die Wrackkennung, Warenart und Menge zugleich Ladung und Zielkapazität. Erst beim tatsächlichen Verladen vermindern sich Wrackmanifest und Verlustbilanz um dieselbe Menge. Die anschließende Lieferung benutzt die reguläre Hafenentladung. Schema 17 speichert Manifest, Auftrag und Ladefortschritt. Beim Laden älterer Spielstände bleiben historische Verluste endgültig. Warenerhaltung gilt unter Berücksichtigung expliziter Quellen (Förderung, Produktion, Szenariostart) und Senken (Verbrauch, Bau, Zerstörung).

## Navigation und wechselnde Ansichten

**ARCH-012:** Orbits sind vorhersehbare Bahnen, keine vollständige Gravitation. Bewegungsbefehle können eine feste Position, eine bewegte Entität oder eine planetenrelative Verteidigungsposition referenzieren. Die Navigation berechnet den Treffpunkt und überprüft ungültige Ziele erneut.

Oberflächennavigation berücksichtigt unterschiedliche Bewegungsprofile für Infanterie und Fahrzeuge, zerstörbare Hindernisse und Tore. Ein bekannter blockierter Weg wird neu geplant oder als Hindernisangriff bewertet. Die Wegfindung umgeht Mauern nicht durch Versetzen von Einheiten.

KI-Gefahrenkarten verwenden bekannte Stellungen. Einheiten reagieren auf neu entdeckte Hindernisse. Änderungen an Toren, Gebäuden und Mauern invalidieren die betroffenen Navigationsdaten.

Alle Oberflächen behalten ihre Simulationsdaten. Nur Darstellung, Animation und Detailobjekte können bei einem Ansichtswechsel entfernt werden. Eine Hintergrundoptimierung ist nur zulässig, wenn sie das relevante Verhalten erhält und durch Vergleichsszenarien geprüft wird.

## KI und Diplomatie als Verbraucher der Simulation

**ARCH-013:** Die KI erhält ein eigenes `FactionObservation` mit eigener Wirtschaft, erlaubten Verbündetendaten, sichtbaren Gegnern und datierten letzten Sichtungen. Regeln und öffentlich bekannte Terraininformationen sind erlaubt; verdeckte gegnerische Absichten sind es nicht.

Strategische Planung, Operationsplanung und taktische Befehle werden mit begrenzten, gestaffelten Rechenbudgets ausgeführt. Eine neue Wahrnehmung kann einen Plan invalidieren. Der Wechsel erhält einen nachvollziehbaren Grund; wiederholte Misserfolge führen zu einer neuen Bewertung statt identischer Endlosschleifen.

Vertragsprüfung ist eine zentrale Abfrage für Durchflug, Landung, Versorgung, Angriff und Bau. Verschiedene Ansichten dürfen keine abweichenden Rechte anwenden. Zusagen reservieren konkrete Einheiten oder Kapazitäten; dieselbe Fregatte wird nicht gleichzeitig zwei Verbündeten versprochen.

Die fachlichen Zustände und Siegbedingungen sind ausschließlich in [AI_DIPLOMACY](AI_DIPLOMACY.md) definiert. Sie werden hier nicht durch vereinfachte globale Feind-/Freund-Schalter ersetzt.

## Speichern und Laden

Ergänzung 1.0.18: Die vier Kurierkapazitäten bleiben der gemeinsame lokale Pool. `ShipmentPhase.BuilderOutbound`, `Building` und `BuilderReturning` bilden einen Baueinsatz ohne Frachtmenge ab; `SourceId` bezeichnet das Kommandozentrum, `TargetId` die Baustelle. Gespeicherte Kennung, Hexweg und Wegfortschritt bleiben während Anfahrt, Arbeit, Unterbrechung und Rückkehr erhalten. Die Baustelle verbraucht Material erst nach Ankunft und zählt nur tatsächliche Arbeit in `BuildProgress`. Die Validierung verhindert Phantomladung, doppelte Besetzung und Überschreiten der zwei Baukapazitäten. Rückbau und Besetzung verwenden die bestehende Ressourcenabwicklung.

Darstellungsinterpolation, separate Turmdrehung und die Kamerafahrt liegen ausschließlich in Runtime. Seit ARCH-017 berechnet der Core die tatsächliche Kurierposition auf der gemeinsamen Straßenkurve und prüft deren Körperbewegung. Die Fahrt umfasst 1,8 Sekunden Animation plus variable Oberflächenvorbereitung während der Atmosphärenblende. Ein Höhen-Cache vermeidet wiederholte Geländeberechnung; der Aufbau verteilt sich auf mehrere Frames. Gesamtdauer und längster Aufbauabschnitt werden getrennt gemessen. `CombatPresentationEvent` ist ein begrenzter, sichtgefilterter Beobachtungsstrom am Simulationsobjekt, kein gespeicherter Weltzustand. Nur echte Schüsse und Zerstörungen erzeugen Einträge; Runtime-Effekte verändern weder Munition noch Trefferpunkte. Nach Laden entstehen die Ansichten aus dem aktuellen Zustand, ohne vergangene Kampfereignisse zu wiederholen. [Umsetzung und Prüfstand](GUI_BEWEGUNG_BAU_NACHWEIS.md).

Lokaler Nachweisstand 1.0.18: 177 Core-Tests und Windows-Build bestanden. Der vollständige Lauf `20261125-204115` umfasst 849 Bedingungen und einen Referenzendzustand mit 103 Gebäuden, 14 Schiffen, 9 Truppen, 16 Kurieren und 2 KI. Nach späteren Sitzungs-/Rahmenkorrekturen bestehen gezielte 720p-Läufe mit 75 und 302 Bedingungen. Die abschließende Aufbauprüfung misst 252,300 ms Gesamtvorbereitung über mehrere Frames und 22,626 ms maximal je Abschnitt. Hardware, p95-Werte, Bilder und die zeitliche Gültigkeit stehen im [Nachweis](GUI_BEWEGUNG_BAU_NACHWEIS.md#gemessenes-lastprofil). Die später implementierte Kollisions-/Platzmachlogik sowie direkte Befehle, Texturnaht und Fokus sind hiervon nicht abgedeckt; ihre gezielten Ergebnisse und offenen Unity-/Gesamtnachweise stehen im neuen Abschnitt ARCH-017.

**ARCH-014:** Ein Spielstand wird an einer konsistenten Tickgrenze aufgenommen. Er enthält aktive Transporte und Reservierungen, eingeladene Einheiten, Bau-/Forschungsfortschritt, Munition, Sichtwissen, KI-Pläne, Verträge, Zusagen, Fristen, Orbits und das laufende Siegprojekt.

Definitionen werden über IDs und Versionen referenziert. Renderobjekte, Dateihandles und unkontrollierte Wallclock-Timer gehören nicht in den autoritativen Zustand. Navigation und Grafik dürfen nach dem Laden aus gespeicherten Fakten neu aufgebaut werden.

Speichern erfolgt über einen Plattformadapter möglichst atomar, mit Schutz des vorherigen gültigen Stands. Unbekannte oder inkompatible Versionen werden verständlich abgelehnt; keine stillschweigende Teilwiederherstellung. Migrationen erst für tatsächlich unterstützte ältere Formate implementieren.

Der aktuelle JSON-Schnappschuss verwendet **Speicherformat 13** einschließlich Boden-/Raumverkehr, Baufahrzeugphasen sowie der bisherigen KI-, Vertrags-, Ziel- und Asteroidenzustände. Überlappende aktive Körper werden abgelehnt und beim Laden nicht versetzt. M9/P22 verwaltet weiterhin acht lokale Plätze über den bestehenden atomaren Dateiadapter. D-041 verlangt während dieser Entwicklung keine dauerhafte Kompatibilität zu alten Spielständen; vorhandene Dateien werden nicht gelöscht. Bereits vorhandene Migrationen bleiben implementiert. Die V11-Übernahme bewahrt bezahltes Baumaterial und den relativen Baufortschritt, verlangt für die Fortsetzung aber ein wirklich anfahrendes Fahrzeug. Historische Nachweise für V1–V11 bleiben historische Nachweise und werden nicht zu einer unbefristeten Supportzusage. Produktversion aus `VERSION`, Unity-Editorversion und Speicherformat sind getrennte Versionsarten.

Abnahme: Vor und nach einem Speichern/Laden bleiben eindeutige IDs, Mengen, Rechte und aktive Phasen identisch. Eine Fortsetzung desselben Befehlsablaufs liefert auf derselben Laufzeit dieselben überprüften Ergebnisse.

## Portabilität und Leistungsnachweis

**ARCH-015:** Eingaben werden als Spielaktionen modelliert, etwa `Select`, `IssueMove`, `Pause` und `OpenPlanet`. Maus, Tastatur, Touch und Controller sind mögliche Adapter. Die erste Oberfläche darf Maus/Tastatur priorisieren; Touch-Unterstützung wird dadurch nicht schon als fertig angesehen.

Keine absoluten Windows-Pfade in Spiellogik, keine direkte Annahme eines frei beschreibbaren Dateisystems und keine fest vorausgesetzten Hintergrundthreads. Auflösung, Texte und Bedienflächen skalierbar halten. Browser- und Mobilgrenzen vor plattformspezifischen Bibliotheken prüfen.

**ARCH-016:** Vor Optimierung messen: Simulationszeit, KI-Zeit, Pfadsuchen, aktive Transporte, Einheitenzahl, Speicher und Renderzeit getrennt erfassen. Wiederholte teure globale Suchen vermeiden; geeignete räumliche Indizes und Ereignisse erst am gemessenen Bedarf ausrichten.

Vorgeschlagene Referenzlast für die spätere Messung: drei Fraktionen, fünf Oberflächen, insgesamt 150 Gebäude, 120 Bodeneinheiten, 60 Kampfschiffe und 20 Transporter. Das ist ein vorläufiges Testszenario, kein versprochenes Einheitenlimit. In M0 Hardware und Zielbudgets festhalten; in M8 tatsächlich messen und gegebenenfalls Scope oder Optimierung begründen.

## Prüfbarkeit und Fehlerdiagnose

Debugwerkzeuge sollen Seed, Tick, Befehle, Inventaränderungen, aktive Reservierungen, KI-Entscheidungsgründe und Vertragszustände reproduzierbar anzeigen können. Der normale Spieler erhält verständliche Ursachen statt interner Identifikatoren.

Die konkreten Nachweise stehen in [ACCEPTANCE_TESTS](ACCEPTANCE_TESTS.md). Regeltests prüfen Integrität und Zustandswechsel; integrierte Tests prüfen Invasion, Diplomatie und Sieg; manuelle Tests prüfen Lesbarkeit und Bedienbarkeit. Reine Dokumentation hat noch keine Laufzeittests bestanden.

## Fahrspuren und Auftragsbögen in 1.0.18

Die autoritative Kurierposition liegt auf der rechten, seitlich versetzten Ableitung der gerundeten Hexroute. Runtime und Kollision verwenden genau diese Position. Ein- und Ausgang im Depot sind getrennt; nur ein tatsächlicher Routenwechsel aus einem Hexzentrum benötigt einen kurzen Übergang auf die Spur. Baustellenwenden und die dafür nötigen Zustände werden gespeichert. Wartende Transporte behalten ihre realen Waren. Bauende Fahrzeuge sind unbewegliche Hindernisse.

Die Bodenpfadsuche prüft sichtbare Fahrzeughüllen entlang ganzer Nachbarsegmente, bevor kooperative Ausweichbewegungen erlaubt werden. Modellhüllen werden an die fachlichen Kollisionsradien angepasst. Zielbögen entstehen aus akzeptierten Controllerbefehlen, verwenden die tatsächlich dargestellte Fahrzeugposition und enden anhand des Simulationsauftrags bzw. beobachteter Schussereignisse. Sie besitzen keinen Einfluss auf Wege, Kampf oder Warenzustände.

## ARCH-018 Bedarfsabhängige Versorgungsdarstellung

Das boolesche Verbindungsraster bleibt im Core als gemeinsames Transportnetz erhalten. ConnectSupply plant eine vollständige Hexroute zwischen eigener Quelle und Ziel, validiert erneut bei Ausführung und verändert erst danach die Zwischenzellen atomar. Endpunkte bleiben Gebäude oder freie Bauplätze. Die Runtime baut keine dauerhaften Straßenmeshes mehr. PrototypeSupplyNetwork zeichnet eigene Verbindungen, reale Warenfahrten und Transferfortschritt bei Bedarf; Auswahl und Logistikansicht verändern keine Simulation. Fahrkorridorversatz und Körperradius bleiben Core-Daten. Geladene Behälter werden nur bei tatsächlicher Fracht dargestellt.

ARCH-018 wird durch T-078–081 ergänzt: Das interne Versorgungsnetz erhält schmale Straßenmarkierungen. Freie Bodenwege speichern Weltsegment-Fortschritt mit `DirectPath` und eine ausstehende Zellzentrierung mit `RecenterToCell`; Simulation und Speicherprüfung verwenden dieselbe Weltinterpolation. Verbundene Befestigungen, Vorschauen und auswahlabhängige Bögen bleiben ausschließlich Darstellung.
