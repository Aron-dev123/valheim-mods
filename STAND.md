# Arbeitsstand (für einen neuen Chat)

Stand: 05.12.2026. Diese Datei fasst zusammen, wo das Projekt steht, wie gearbeitet wird und was offen ist.
Details zu allen Funktionen stehen in der [README](README.md); der Code ist ausführlich (deutsch) kommentiert.

## Projekt in Kürze

Drei Valheim-Mods (BepInEx + Harmony, .NET SDK 8, `dotnet build -c Release` im jeweiligen Ordner):

| Ordner | Was | Nach Änderungen |
|---|---|---|
| `Breitengrade/` | Haupt-DLL: Weltgenerierung, Planetos-Karte, Mauer, Bosse, Straßen, Intro, Fernsteuerung | **Spiel neu starten** (DLL ist gesperrt, solange Valheim läuft; Build kopiert nach `BepInEx\plugins`) |
| `Breitengrade.Bau/` | Stadtbau (Häuser, Wahrzeichen, Schatzhäuser, Castle Black) | **kein Neustart**: Build legt eine DLL mit Zeitstempel in `BepInEx\breitengrade_bau`, im Spiel `neu <Stadt>` lädt sie |
| `Heldenpfad/` | Heldenregeln (Skills ohne Obergrenze, Werte pro Kill, dauerhafte Boss-Kräfte …) | Spiel neu starten |

Valheim liegt unter `C:\Program Files (x86)\Steam\steamapps\common\Valheim`, Log: `BepInEx\LogOutput.log`,
Configs: `BepInEx\config\aron.valheim.*.cfg`, Stadtpläne je Welt: `BepInEx\config\Breitengrade\staedte_<Welt-ID>.txt`
(+ `.bosse` besiegte Bosse, `.schatz` Schatzhaus-Türen).
Aktuelle Testwelt des Users: Welt „Planetos“, ID 1470874538 (neu am 05.12.), Charakter „Held“.

## Regeln des Users (immer einhalten)

- Antworten, Code-Kommentare, Logs und README **deutsch**; **sichtbare Texte im Spiel englisch**.
- Nach jeder Änderung sagen, ob der User **neu starten, eine neue Welt erstellen oder nichts** tun muss.
- **Nie etwas herunterladen ohne ausdrückliche Erlaubnis**; besuchte Websites vorher auf Sicherheit prüfen.
- Bei PC-Diagnosen nur lesen; Fixes am System vorher erfragen.
- **Commit/Push nur auf Anweisung.** Spielstände nie verändern. Kein Audio abspielen. Valheim nicht selbst starten.
- Die Fan-Karte von Planetos gehört nicht ins Repo (nur die daraus erzeugte `Planetos.biome.gz`).

## Arbeiten im laufenden Spiel (Fernsteuerung)

Wenn der User in einer Planetos-Welt ist, führt die Mod Befehle aus `BepInEx\claude\befehl.txt` aus (eine Zeile je
Befehl) und schreibt das Ergebnis nach `antwort.txt` (`BILD <Pfad>` je Foto, am Ende `FERTIG <Uhrzeit>`):
`laden`, `neu <Stadt|alle>`, `foto <Stadt> [1,2,8]`, `kamera x y z bx by bz name`, `tp <Stadt>` / `tp x z`,
`teile`, `staedte`, `intro` (jede Intro-Folie fotografieren). Fotos landen in `BepInEx\fotos`.

**Sichere Fotos:** `kamera` teleportiert die Figur zum Blickziel. In jeder Stadt steht ein Boss vor dem Schatzhaus
(Hardhome/Thenn: starke Wachen). Die Figur muss mindestens 140 m von unbesiegten Bossen bleiben → nur in Städten mit
besiegtem Boss fotografieren (siehe `.bosse`-Datei) oder Blickziel weit weg wählen. Am Ende `tp -8310 495` (Startplatz).

## Was zuletzt gemacht wurde (alles noch NICHT committet)

Seit dem letzten Commit (`ea748ef`, Breitengrade 2.4) sind viele Änderungen offen, u. a.:

- **Castle Black** als Burg direkt am Fuß der Mauer (120 × 100 m, `Breitengrade.Bau/CastleBlack.cs`), Moder und
  Schatzhaus im Hof, Zickzack-Treppe bis auf die Krone, altes Dorf (Mole's Town) einmal abgeräumt.
- Schatzhäuser: keine Barren höherer Biome, mehr Münzen, Werkbank-Stufen nach benötigter Werkbank, Platz vor
  Schmelz-Ausgaben, Schild „<Boss>'s Key“ über dem Tor, Wegweiser-Steine (Vegvisire werden in den Orten des Spiels
  gesucht, `wegstein_orte.txt`), Doppeltüren richtig herum, Lands of Always Winter aus Kristall, „Land of Fire“ heißt
  jetzt „Ashlands“. Stadtbauten nehmen keinen Schaden von Bossen.
- **Mauer 360 m**, Berge in 800 m um die Mauer etwa auf Castle-Black-Höhe (`Breitengrade/WallTerrain.cs`).
- **Mauer-Glitch behoben** (aus der Nähe zu dick, Treppe verdeckt; aus der Ferne Stufe): Valheim glättet im fernen
  Gelände (10-m-Raster) jeden Punkt mit > 10 m Unterschied zum Nachbarn (`HeightmapBuilder.Build`, nur
  `m_distantLod`). Fix: Postfix auf `Build` rechnet die Mauerpunkte neu, ferne Mauer 0,4·Raster schmaler
  (`Patch_HeightmapLodScale` in WallTerrain.cs, `Planetos.WallHeight`).
- **Planetos-Intro** (`Breitengrade/PlanetosIntro.cs`, Bilder in `Breitengrade/Intro/*.jpg`, eingebettet):
  8 Folien mit Fotos aus dem Spiel. Kommt bei der ersten Ankunft eines Charakters in einer Planetos-Welt
  (Merker im Charakter `m_customData["Breitengrade.Intro.<Welt-ID>"]`), bei neuen Charakteren statt Valheims
  Video/Walküren-Text. Esc → „Skip intro“, Figur bewegt sich währenddessen nicht, `bg_intro` zeigt es erneut.
  Die Heldenfolie liest die Werte aus der Heldenpfad-Config.
- **Mehrere Helden**: Jeder Name aus `Namen` (Heldenpfad-Config) gilt auch als „<Name> <Zusatzwort>“ aus Buchstaben
  oder Ziffern, Groß/Klein egal (`Held`, `Held a`, `held b`; nicht `Helda`). Valheim lässt keine Ziffern in
  Charakternamen zu (vom User geprüft), daher Buchstaben. Regel in `Hero.IsName` (Heldenpfad/Plugin.cs), dieselbe
  Prüfung in der Heldenfolie des Intros (PlanetosIntro.cs).
- **Hero Statue** (Heldenpfad, `Heldenpfad/Tausch.cs`, Abschnitt `Tausch` der Config): 16 m westlich vom StartTemple,
  nur lokal (Grausten-Sockel + Runenstein, Bauteile ohne Netz/Logik kopiert). E → Eingabefeld (Anzahl Skill-Level),
  10 Ressourcenpunkte = +1 Level in jedem Skill, nie unter 200 (`Mindestwert`). Ressourcenpunkte = kleinster der drei
  Kill-Boni. Anzeige „Resource points: N“ schwach unter der Minikarte. Intro-Heldenfolie hat eine Zeile dazu.
  **Noch ungetestet im Spiel**: Aussehen/Lage per Foto prüfen (Log `[Tausch]` nennt auch Statuen-Prefabs des Spiels,
  falls eine echte Statue besser passt), Hover-Text, Eingabefeld, Anzeige-Position.
- **Planetos-Test-Portale** (`TestPortals.BuildPlanetos`): Ring 26 m um den Tempel, je ein Portal in jedes Biom außer
  Meadows und nach Essos/Sothoryos. In der Config des Users ist `TestPortale = true` (nur zum Testen; auf `false`
  setzen baut alle Test-Portale beim nächsten Laden wieder ab). Noch ungetestet: Log `[Portale]` prüfen (Suchzeit,
  Ziele), Lage per Foto.
- **Gegenstände beim Tod behalten** (Heldenpfad, `Patch_KeepItems` in Heldenpfad/Plugin.cs, Config `Inventar` →
  `BeimTodBehalten`): Für den Helden fällt `Player.CreateTombStone` weg (kein Grabstein, Ausrüstung bleibt
  angelegt), dazu keine Todesmarkierung auf der Karte. Skills wie bisher (nur Fortschritt weg). Heldenfolie des
  Intros nennt es. **Noch ungetestet im Spiel.**
- Mod-Paket für Freunde: `pakete/Planetos-Modpaket-2026-12-05.zip` (DLLs + Configs + `ANLEITUNG.txt`;
  `pakete/` ist in `.gitignore`). Nach Änderungen neu bauen.

## Offen / als Nächstes

1. **Im Spiel prüfen** (Neustart nötig, noch nicht getestet):
   - Intro startet automatisch beim ersten Betreten einer Planetos-Welt mit schon gespieltem Charakter;
     „Skip intro“ im Esc-Menü ohne Walküre schließt nur die Folien (kein Respawn).
   - Mauer bei Castle Black aus der Nähe (Treppe sichtbar, Burghof frei) und aus der Ferne (keine Stufe).
     Messhilfe: `neu Castle Black` schreibt `[Mauer] Profil nah/fern …` ins Log (Funktion `LogTerrainLod` in
     `Breitengrade.Bau/CastleBlack.cs`) – **danach wieder entfernen**.
   - Intro-Bild `Breitengrade/Intro/6_wall.jpg` ist von vor dem Mauer-Fix → neu fotografieren (z. B. von der Krone
     oder Castle Black von Süden), auf 1280 × 720 JPG verkleinern, DLL neu bauen.
   - Per Fernsteuerung `intro` alle Folien fotografieren und Layout prüfen.
2. Danach dem User einen Commit vorschlagen (nur auf seine Anweisung committen).
3. **Punkt 15** aus der Liste nach dem Durchspielen: „Portal in die POIs“ – noch unklar, was genau gemeint ist
   (jedes POI um die Städte oder nur schwer erreichbare Orte wie „The Prison“?). Beim User nachfragen.
4. Kleinigkeit: Das Schild über dem Schatzhaus ist ein normales Valheim-Schild und nur aus der Nähe lesbar.
