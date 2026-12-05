# Valheim Mods

Eigene Mods für Valheim, gebaut mit BepInEx und Harmony.

## Mods

### Breitengrade

Kein Ozean mehr: Die Welt ist ein großer Kontinent, und die Biome liegen wie Klimazonen
von Süden nach Norden:

Ashlands → Plains → Meadows → Swamp → Mistlands → Black Forest → Mountain → Deep North

![Biom-Vorschau](biom-vorschau.png)

- Gilt **nur** für Welten mit dem Namen aus der Config (Standard: `Breitengrade`).
  Alle anderen Welten bleiben unverändert.
- Grenzen, Welligkeit, Mindesthöhe und Berg-Anhebung lassen sich in
  `BepInEx\config\aron.valheim.breitengrade.cfg` einstellen.
- Die Bandbreiten orientieren sich an den Flächenanteilen normaler Welten,
  Meadows liegt aber immer in der Mitte (Startpunkt).
- Die Anzahl der Strukturen (Krypten, Dungeons, Dörfer, Türme …) wird an die Fläche
  jedes Bioms angepasst, damit die Dichte wie in normalem Valheim bleibt. Grundlage ist
  die Biom-Fläche je 500-m-Ring um die Weltmitte, gemessen an einer normalen Welt.
- Strukturen, die nur in einem bestimmten Abstand zur Mitte erscheinen dürfen, bekommen
  einen größeren Abstandsbereich, wenn ihr Biom bei uns woanders liegt.
- Ashlands und Deep North sind festes Land, ohne Meeresflächen.
- Großes Meer östlich vom Start (Wasser ca. 1/8 der Karte) mit einer großen Insel
  (ca. 1/20 der Karte): im Norden Meadows, im Süden Plains. Position und Größe sind
  in der Config einstellbar (Abschnitt `Meer`). Dort gibt es auch wieder Wasser-Orte
  wie Schiffswracks, in passender Dichte.
- Geländehöhe nach Breitengrad: südlich des Black Forest so hoch wie normales Land
  (Valheim färbt hohes Gelände verschneit), im Black Forest nach Norden ansteigend mit
  Schneekuppen, ab Mountain frei (`HoeheSueden`, `HoeheNordrandBlackForest`).
- Ashlands als eine große Hauptinsel: Valheim unterscheidet Hauptinseln (großes Land,
  viel Lava) und Nebeninseln (klein, kaum Lava). Das ganze Band gilt als Hauptinsel
  (`AshlandsHauptinsel`, 0 bis 1).
- Weltgröße einstellbar (`Weltgroesse`, Standard 3 = 30 km Radius statt 10 km). Bänder,
  Meer, Strukturmengen, Karte, Weltrand und das Biom-Raster wachsen mit. Andere Welten
  bleiben normal groß. Eine neue Welt dauert beim Erstellen deutlich länger.
- Konsolenbefehl `bg_hier` (F5): schreibt die Biom-Daten der eigenen Position ins Log.
- `god` gibt zusätzlich unendliche Ausdauer, `bg_ausdauer` schaltet sie auch ohne God-Modus an/aus.
- Große Karte: unter dem Biom-Namen stehen X, Z und die Bodenhöhe unter dem Mauszeiger.
- `bg_tp X Z`, `bg_tp X Höhe Z` oder `bg_tp Markierungsname`: Teleport. `bg_pins` listet alle
  Markierungen mit Koordinaten. Portal „Weltrand-Test“ am Start führt an den äußersten Landpunkt.
- Fotos (zum Prüfen der Städte): `bg_foto` (Stadt in der Nähe), `bg_foto Name`, `bg_foto hier`
  (rundum von der eigenen Position) und `bg_rundgang [ab Nummer]` (alle Städte nacheinander).
  Mittag, klares Wetter, ohne Anzeigen; Bilder landen in `Valheim/BepInEx/fotos/`.
- `bg_wasser` schreibt zusätzlich alle Renderer mit Ashlands-Wasserwerten in der Nähe ins Log.
- **Fernsteuerung (Entwicklung):** Der Stadtbau steckt in einem eigenen Modul
  (`Breitengrade.Bau/`, wird nach `Valheim/BepInEx/breitengrade_bau/` gebaut) und kann im laufenden
  Spiel neu geladen werden. Befehle in `Valheim/BepInEx/claude/befehl.txt` (eine Zeile je Befehl)
  führt die Mod im Spiel aus und schreibt die Ergebnisse nach `antwort.txt`:
  `laden`, `neu Stadt` (abreißen und neu bauen), `foto Stadt [1,2,8]`, `kamera x y z bx by bz name`,
  `tp Stadt`, `teile` (alle Bauteile mit Maßen), `staedte`, `intro` (Planetos-Intro zeigen und jede Folie fotografieren). Das Spiel läuft dafür auch im Hintergrund weiter.
- Weltgröße höchstens 1,55: Größer würde Valheims Objektraster (512 × 512 Felder à 64 m)
  sprengen; dessen Speicherformat ist an mindestens acht Stellen fest darauf ausgelegt.
- Leistungsprotokoll (`LeistungsProtokoll`): alle 15 Sekunden FPS, Objekte, Kreaturen und
  Geländeaufrufe im Log unter `[Leistung]`.
- Magierhaus (`Magierhaus`, Standard aus): Auf einem hohen, steilen Podest in den Meadows (westlich vom
  Start, Höhe `PodestHoehe`) steht eine Halle aus schwarzem Marmor mit Galdr-Tisch, Thron und
  Feuerschalen, daneben ein Portalturm mit mehreren Etagen (verbunden durch Treppen an der
  Südwand, je Etage eigenes Licht). Am Start steht nur ein Portal „Magierhaus“. Die Bauten brauchen keine
  Stütze, nehmen keinen Schaden, die Feuer brennen ewig. Vorbild: „The Wizard's Rook“.
  Wird es abgeschaltet, reißt die Mod ein schon gebautes Magierhaus beim nächsten Laden ab; der
  Tafelberg verschwindet, Bäume und Steine am alten Hang kommen auf den Boden.
- Test-Portale (`TestPortale`, Standard aus): Portal-Platz am Start. Der Boden um die Weltmitte wird eingeebnet (100 m, `SpawnEinebnen`).
  Darauf stehen zwei Ringe aus Portalen:
  - innen je eins in jedes andere Biom plus „Insel Meadows“ und „Insel Plains“,
  - außen Reisepunkte, je Band vier über die Breite verteilt („Plains Fernwest“, „Plains West“,
    „Plains Ost“, „Plains Fernost“ …).
  Alle Ziele werden auf der Karte markiert (`TestPortale`, `Reisepunkte`, `PortaleAufKarte`).
  In **Planetos** stehen stattdessen in einem Ring (26 m) um den Tempel je ein Portal in jedes Biom außer Meadows
  („Biome Swamp“, „Biome Deep North“ …) und in die anderen Kontinente („Continent Essos“, „Continent Sothoryos“).
  Die Ziele liegen tief im Biom (250 m rundum dasselbe), flach und trocken, mindestens 400 m von Städten (Bosse) und
  300 m von der Mauer, möglichst nah am Start (Kontinente: nah an deren Mitte). Fehlende Portale werden auch in
  schon erstellten Welten nachgerüstet.
  Abgeschaltet baut die Mod alle von ihr aufgestellten Portale samt Kartenmarkierungen wieder ab;
  selbst gebaute Portale bleiben.
- Die Bänder werden intern in Teilgebiete zerschnitten, damit Biom-Varianten
  (z. B. „Dark Meadows“, „Bog Swamp“) und ihre speziellen Orte entstehen können.
- Im Multiplayer brauchen alle Spieler (und der Server) die Mod.
- Ohne Ozean gibt es keine Seeschlangen, Leviathane und Schiffswracks.
- Im Log (`BepInEx\LogOutput.log`) stehen unter `[Strukturen]` und `[Diagnose]`
  die angepassten Mengen und die Biom-Varianten.

Vorschau der Karte ohne Spielstart (`tools/BiomVorschau`):

```
dotnet run -- ../../biom-vorschau.png [seed] [grenzen] [welligkeit]
```

### Planetos

Eine zweite Welt-Variante: Welten mit dem Namen **Planetos** werden nach einer groben
Biom-Karte von Planetos (Westeros, Essos, Sothoryos und die fernen Kontinente) aufgebaut.

![Planetos-Welt](planetos-welt.png)

- Norden/Schnee → Deep North, Süden → Ashlands (Hauptinsel), Grasland → Meadows,
  nördliches Grasland → Black Forest, Wüste → Plains, Dschungel → Mistlands,
  Mountain als Streifen südlich der Mauer, ein paar Sümpfe in der Mitte (Essos, die Eng).
- Der Startpunkt liegt in der Mitte von Westeros. Jede Stadt hat genau einen Pin auf der Karte: das
  Boss-Symbol, wenn dort ein Boss wacht, sonst das Haus (Hardhome, Thenn); hin kommt man mit `bg_tp Ortsname`.
- **Intro**: Bei der ersten Ankunft eines Charakters in einer Planetos-Welt (gemerkt im Charakter je Welt;
  bei einem neuen Charakter statt Valheims Video und Walküren-Text) kommen Folien mit Beispielbildern, die alle Regeln erklären: Städte, Schwierigkeit,
  Bosse in den Städten, Schlüssel und Schatzhäuser, Wegweiser-Steine, die Mauer und (wenn Heldenpfad geladen
  ist) die Heldenregeln mit den Werten aus dessen Einstellung. Blättern mit Pfeiltasten, A/D, Leertaste, Enter
  oder Maustasten (die Figur bewegt sich dabei nicht); überspringen wie beim normalen Intro mit Esc → „Skip intro“. Solange die Folien offen sind,
  wartet die Walküre. `bg_intro` zeigt sie jederzeit noch einmal. Die Bilder liegen in `Breitengrade/Intro/`.
- **Schwerer**: Alle Gegner und Tiere (auch Bosse) haben dreifache Lebenspunkte und machen dreifachen
  Schaden (`GegnerLeben`, `GegnerSchaden` im Abschnitt Planetos, 1 = normal).
- **Bosse**: Die Bosse leben in den Städten ihres Bioms und nur dort: Eikthyr in jeder Wiesen-Stadt,
  der Älteste im Schwarzwald, Bonemass im Sumpf, Moder in den Bergen, Yagluth in den Ebenen, die
  Königin in den Nebellanden, Fader in den Aschlanden. Das Finale ist Kall Fimbulbringer, nur im Land of
  Always Winter (Hardhome und Thenn haben keinen Boss). Jeder steht vor dem Schatzhaus der Stadt und
  lässt beim Tod zusätzlich zur normalen Beute einen Schlüssel fallen (z. B. „Bonemass Key“). Der öffnet
  die Schatzhäuser aller Städte dieses Bosses und wird nicht verbraucht. Kall hat drei Phasen: sein
  Schlüssel fällt erst, wenn keine Phase mehr lebt. Die alten Boss-Altäre entstehen nicht mehr; schon
  gebaute rufen keinen Boss mehr. Im Log unter `[Bosse]`.
  Nach dem Kill wandert der Pin dieser Stadt (abgehakt) an die Tür des Schatzhauses: „Stadt Treasury“.
  Besiegte Bosse merkt sich die Mod je Welt (`staedte_<Welt-ID>.txt.bosse`): Wird die Stadt neu gebaut,
  kommt der Boss nicht wieder. In einer neuen Welt wacht in jeder Stadt wieder ein Boss.
- **Wegweiser-Steine**: Am Startplatz steht ein Vegvisir; er deckt die Karte um alle Eikthyr-Städte
  auf. In jedem Schatzhaus steht der Stein zum nächsten Boss (Eikthyr → Ältester → Bonemass → Moder →
  Yagluth → Königin → Fader → Kall). Auch die alten Vegvisir-Steine in der Welt decken die Städte ihres
  Bosses auf, statt einen Altar zu markieren. Alle Texte im Spiel sind englisch.
  Die Vegvisir des Spiels gehören zu Orten; die Mod kopiert den Stein aus dem Ort und meldet ihn als
  eigenes Objekt an (`BG_Wegstein_<Boss>`), damit er in Städten stehen und gespeichert werden kann.
- **Die Mauer**: ein sehr hoher, schmaler Wall quer über Westeros (`MauerHoehe`, Standard 360 m),
  ohne Lücke von der West- bis zur Ostküste. Sie ist die Grenze: südlich Mountain, nördlich und
  oben Deep North. Auf der Mauer wächst nichts, es erscheinen keine Kreaturen und keine Locations.
  Aus der Ferne ist sie genauso hoch wie aus der Nähe und ragt aus der Nähe nicht vor der echten Mauer heraus:
  Valheim glättet im fernen Gelände (10-m-Raster) jeden Punkt, der über 10 m von einem Nachbarn abweicht, das
  machte die Krone niedriger und den Fuß bis zu 10 m dicker. Die Mod rechnet die Punkte an der Mauer danach
  neu und tastet die Mauer dort 4 m schmaler ab, damit die groben Flächen innerhalb der echten Mauer bleiben.
  Berge an der Mauer bleiben etwa auf der Höhe von Castle Black (weiche Obergrenze: höchstens ca. 20 m
  darüber, steigt um 15 cm je Meter Abstand und läuft zwischen 500 und 800 m aus; nie höher als 25 m
  unter der Krone), und nördlich fällt das Land nicht mehr steil ab: es steigt bis an die Mauer auf die
  Höhe der Südseite und fällt über ca. 350 m sanft ab. Bäume und Steine in schon erzeugten Gebieten setzt
  die Mod auf den neuen Boden, einmal und nach jeder Änderung der Mauerhöhe (`.mauergelaende`,
  `.mauerboden`).
  Bei Castle Black führt ein Tunnel durch die Mauer (Steinwände, Decke, Fackeln, Doppeltore an beiden
  Enden); darüber ist die Mauer aus Steinen geschlossen (Krone und gestufte Flanken). Die Tore öffnet
  nur Fader's Key. Die Straßen nach Hardhome und Thenn laufen hindurch.
  Vor dem Tunnel steht die Burg Castle Black wie in der Serie direkt am Fuß der Mauer; die ganze Stadt
  ist die Burg (120 × 100 m, kein Dorf davor). Eine Ringmauer aus Stein läuft von der Mauer um den
  Burghof und an beiden Seiten wieder in die Mauer hinein (Tor mit Tortürmen im Süden, Ecktürme mit
  Leuchtfeuern). Im Hof stehen der runde King's Tower neben dem Tunnel, das Schatzhaus mit Moder davor,
  Speisesaal, Kaserne, Türme des Lord Commanders und des Maesters, Waffenkammer, Küche, Ställe und die
  Ruine von Hardin's Tower; eine Holztreppe führt im Zickzack an der Mauer hinauf bis auf die Krone.
  In älteren Welten zieht Castle Black einmal an die Mauer; das alte Dorf (Mole's Town) wird abgeräumt.
- **Städte** an den Orten (nach einer Karte mit Ortsnamen), selbst gebaut aus Bauteilen wie das
  Magierhaus: eine eingeebnete Fläche (so groß wie früher eine Meadows-Stadt, große Orte größer),
  Stadtmauer mit Türmen und Toren, ein Straßenkreuz, Häuser in Blöcken und ein Wahrzeichen nach
  der Lore – z. B. Winterfell (Great Keep, Türme, Broken Tower, Godswood frei, doppelte Mauer),
  King's Landing (Red Keep, Great Sept mit sieben Türmen, Dragonpit), Oldtown (gestufte Hightower
  mit Leuchtfeuer, Citadel), Meereen/Astapor/Old Ghis (Stufenpyramiden), Harrenhal (fünf riesige,
  teils zerfallene Türme), Vaes Dothrak (Horse Gate, Godsway, Zelte), Storm's End (Rundturm),
  Braavos (Titan), Asshai (schwarzer Stein), Valyria/Yeen/Ashlands (Ruinen), Hardhome und
  Thenn (Hütten), Moat Cailin (Pfahlbauten). Material und Dachform je Ort (Holz, dunkles Holz, Stein,
  schwarzer Marmor, Grausten; Lands of Always Winter ganz aus Kristall). Häuser in mehreren Formen (einfach, zweistöckig, L-Form,
  Wohnturm, mit Schornstein oder Vordach), mit Türen zur Straße und etwas Einrichtung; Fackeln an
  den Hauptstraßen, Brunnen und Marktstände am Platz. Alle Bauteile sind geschützt. Die Städte werden einmal je Welt
  geplant (`BepInEx/config/Breitengrade/staedte_<Welt-ID>.txt`) und dann eine pro Sekunde gebaut.
  Regionen sind keine Städte: The Neck heißt jetzt Moat Cailin, The Sorrows heißt Chroyane, Land of
  Fire heißt Ashlands; The Red
  Waste, Sothoryos und Ulthos gibt es nicht mehr (ihre Bauteile werden einmal abgeräumt, die Fläche
  bleibt eben). Ashlands und Lands of Always Winter bleiben. In Städten gibt es keine Lava.
- **Straßen** zwischen den Städten, direkt in die Geländetextur gemalt (keine Bauteile): die großen
  Straßen nach King's Landing (Kingsroad bis Castle Black, Roseroad bis Oldtown, Goldroad, nach
  Storm's End und Harrenhal) gepflastert, alle anderen als Feldweg. Die Wege werden um Wasser und
  Berge herum gesucht und einmal je Welt gespeichert (`strassen_<Welt-ID>.txt`). An den
  Stadtausgängen und alle 1,5 km stehen Wegweiser (Pfosten mit Schildern: Ziel, Pfeil, Entfernung).
  In den Städten: gepflasterte oder erdige Hauptstraßen und Platz, Gassen zwischen den Häusern,
  Gärten mit Zaun und Baum, Marktstände mit Dach, Bäume, Holzstapel, Banner an den Burgen.
- **Schatzhaus**: Jede Stadt hat ein eigenes Schatzhaus aus Stein (zwei Stockwerke, Zinnen,
  Feuerschalen), frei neben dem Wahrzeichen, abseits der Hauptstraßen, mit dem Tor zur Stadtmitte.
  Es ist so groß, dass alles hineinpasst (die Mod probiert die Einrichtung vorher aus und baut es dann
  ein Stück größer). Das Tor ist bis oben geschlossen und mit dem Schlüssel des Bosses verschlossen.
  Darin stehen: Truhen randvoll mit den Ressourcen des Bioms (Erze, Barren, Holz, Felle, Pflanzen,
  Saatgut, Edelsteine, Münzen …), je eine Truhe für jedes frühere Biom, alle Werkbänke dieses Bioms und
  aller früheren voll ausgebaut (Grundwerkbänke zuerst; ohne Windmühle), Münzhaufen und der
  Wegweiser-Stein zum nächsten Boss (die Vegvisire des Spiels stecken in anderen Orten; die Mod sucht
  sie beim ersten Start einmal und merkt sich die Orte in `wegstein_orte.txt`). Säle und Türme sind wieder nur Säle und Türme.
  Eine Werkbank zählt erst ab dem Biom, ab dem man auch die Werkbank hat, an der man sie baut
  (Ofen, Spinnrad: Kunsthandwerkstisch, der zählt ab der Ebene; Hochofen ab der Ebene). Barrenstapel
  als Schmuck nur, wenn ihr Metall zum Biom gehört. Vor der Ausgabe von Schmelzen und Köhlereien
  bleibt Platz. Über dem Tor hängt ein Schild mit dem Namen des Schlüssels (z. B. „Eikthyr's Key“).
  Vor dem Tor bleibt Platz für den Boss (dort steht kein Bau des Wahrzeichens).
  Ausbauten stehen in Reichweite ihrer Werkbank, gemessen wie im Spiel (Blasebälge: 2 m). Passt etwas
  trotz größerem Haus nicht, wächst das Haus nicht endlos weiter, sondern das Log nennt die Teile.
  Hardhome und Thenn: das Schatzhaus ist offen, aber sehr starke Wachen (zwei Sterne) stehen drinnen
  und davor. Wird eine Stadt neu gebaut (`neu Stadt`), kommen Truhen und Werkbänke neu, der Boss nur,
  wenn er noch nicht besiegt war. Nach diesem Update baut die Mod beim ersten Laden alle Städte neu.
- **Ruinen** haben keine Löcher: Die Bauteile sind stark beschädigt (Risse) und die Gebäude
  unterschiedlich hoch abgebrochen, ohne Dach. In normalen Städten zeigen einzelne Teile Altersspuren.
- Die Biom-Karte (`Breitengrade/Planetos.biome.gz`) wird mit
  `tools/PlanetosKarte/umwandeln.py` aus einer Fan-Karte erzeugt. Die Fan-Karte selbst
  liegt nicht im Repo.

### Heldenpfad

Eigene Regeln für Charaktere mit bestimmten Namen (`Namen` in
`BepInEx/config/aron.valheim.heldenpfad.cfg`, Standard `Held`). Jeder Name gilt auch mit Leerzeichen
und einem Zusatzwort dahinter, Groß/Klein egal: `Held`, `Held a`, `held b` … (Valheim erlaubt keine Ziffern
im Namen; ein ganzes Wort wie `Held Ragnar` zählt auch, `Helda` nicht). Alle anderen Charaktere spielen normal.

- **Skills ohne Obergrenze**: Die Level steigen über 100 hinaus. Jedes Level kostet gleich viel
  Erfahrung, so viel wie Level 5 im normalen Spiel (`XpWieLevel`).
- **Wirkung über Level 100**: Schaden (auch beim Holzfällen und Abbauen) wächst ohne Grenze mit,
  Level 200 macht doppelt so viel Schaden wie Level 100 (`SchadenLinear`). Alles andere (weniger Ausdauer
  pro Schlag, schneller laufen, Bauen, Bogen spannen …) wird ebenfalls besser, nähert sich aber einem
  Grenzwert, damit Kosten nie auf null fallen (`WirkungGrenzwert`, Standard 2: Level 200 halber Weg,
  Level 300 zwei Drittel). Was Valheim selbst als Spanne begrenzt (z. B. Ausdauer beim Rennen,
  Ausweichen, Schleichen), bleibt beim Wert von Level 100.
- **Immer ausgeruht**: Der Rested-Buff läuft nie ab (`ImmerAusgeruht`).
- **Skills beim Tod**: Der Held verliert keine Skill-Level, nur den Fortschritt zum nächsten Level
  (`BeimTodBehalten` im Abschnitt Skills).
- **Gegenstände beim Tod**: Der Held behält alles, was er dabei hat: kein Grabstein, die Ausrüstung bleibt
  angelegt, keine Todesmarkierung auf der Karte (`BeimTodBehalten` im Abschnitt Inventar). Das Essen ist wie
  im normalen Spiel weg.
- **Boss-Kräfte dauerhaft**: Eine am Opferstein gewählte Kraft (Eikthyr, Ältester …) läuft nach dem
  Wirken nie ab, auch nicht nach Tod oder Neuladen (`KraefteDauerhaft`). Wirkt man später eine andere,
  bleiben die früheren ebenfalls aktiv (`KraefteStapeln`).
- **Grundregeneration**: Leben kommt auch ohne Essen zurück, alle 10 Sekunden 4 % vom Maximum
  (`LebenProzent`), Essen zusätzlich. Eitr ebenso, zusätzlich zur normalen Eitr-Regeneration (`EitrProzent`).
- **Dauerhafte Werte pro Kill**: Jeder getötete Gegner gibt dauerhaft Leben, Ausdauer und Eitr, je
  nach Biom, in dem er stirbt: Meadows +1, Black Forest +2, Swamp und Ocean +3, Mountain +4,
  Plains +5, Mistlands +6, Ashlands +7, Deep North +8 (einstellbar). Gegner mit einem Stern geben das
  Doppelte, mit zwei Sternen das Dreifache. Tiere wie Rehe und Hasen zählen auch; gezähmte Tiere und
  Trainingspuppen nicht. Es zählt jeder Gegner, den man in den letzten 20 Sekunden getroffen hat (auch
  wenn er an Feuer, Gift oder Sturz stirbt). Kills ohne Bonus stehen mit Grund im Log. Die Werte werden
  im Charakter gespeichert.
- **Ressourcenpunkte gegen Skills**: Der Bonus aus Kills heißt im Spiel „resource points“. Am Startplatz steht
  16 m westlich vom Tempel, außerhalb des Rings der Bosssteine, die „Hero Statue“ (Grausten-Sockel mit Runenstein).
  Mit E öffnet sich ein Eingabefeld: Man gibt ein, wie viele Skill-Level man kaufen will. Jedes Level kostet 10
  Punkte (`PunkteProLevel`) und gibt +1 Level in **jedem** Skill. Leben, Ausdauer und Eitr sinken um die Punkte,
  aber nie unter 200 (`Mindestwert`, Grundwert ohne Essen); wer mehr eingibt, bekommt so viel wie möglich. Die Statue
  steht nur auf dem eigenen Rechner (nicht gespeichert, jeder Spieler sieht seine eigene), abschaltbar mit `Statue`.
- **Anzeige**: Oben rechts unter der Minikarte stehen in schwacher Schrift die Ressourcenpunkte des Helden
  (`RessourcenAnzeige`).
- **Inventar**: Ausrüstung nutzt sich nicht ab (`KeineHaltbarkeit`) und das Tragegewicht ist
  unbegrenzt (`UnbegrenztTragen`). Plätze und Stapelgrößen sind normal.
- **Balken mit Höchstlänge** (für alle Charaktere): Die Balken für Leben, Ausdauer und Eitr wachsen nur bis
  300 Punkte (`LebenBalkenMax`, `AusdauerBalkenMax`, `EitrBalkenMax`, 0 = normal). Darüber bleiben sie
  gleich lang und die Striche rücken enger zusammen.
- **Gärfass** (für alle): Met und Tränke sind nach einem halben Spieltag fertig (`DauerTage`, 0 = normal).
  Gilt auch für Fässer, die schon gären.
- Konsolenbefehl `held`: Kills, Bonus, Ressourcenpunkte, dauerhafte Boss-Kräfte und alle Skill-Level.

## Voraussetzungen

- Valheim (Steam)
- [BepInExPack_Valheim](https://thunderstore.io/c/valheim/p/denikson/BepInExPack_Valheim/) im Valheim-Ordner
- .NET SDK 8

## Bauen

Im Ordner einer Mod:

```
dotnet build
```

Die fertige DLL wird automatisch nach `Valheim\BepInEx\plugins` kopiert.
Liegt Valheim nicht im Standard-Steam-Ordner, eine `Directory.Build.user.props`
anlegen und dort `ValheimPath` setzen.

## Hinweis

Spiel-DLLs (z. B. `assembly_valheim.dll`) und Spielstände gehören nicht ins Repo.
Das Projekt verweist nur auf den lokalen Valheim-Ordner.
