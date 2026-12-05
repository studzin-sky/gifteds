# GIFTEDS — Game Design Document (v0.5)

## 1. Wizja projektu
* **Gatunek:** 2D Action Platformer Roguelike (dynamika, biomy i progresja w stylu *Dead Cells*) połączony z kanapową bijatyką dla 1–4 graczy na jednym ekranie (duch *Little Fighter 2*).
* **Platforma docelowa:** Xbox (Series X|S, Xbox on PC / Microsoft Store) oraz PC (Linux/Windows).
* **Styl wizualny:** Pixel Art (docelowa siatka sprite'ów ok. `64×64 px` lub `48×64 px`) o smukłych, anime'owych proporcjach i taktycznej, surowej estetyce inspirowanej *Attack on Titan* (bohaterowie) oraz *Fullmetal Alchemist* (bossowie-lalkarze).
* **Motyw przewodni:** Zwykli ludzie z różnych zakątków świata, u których przebudził się żywiołowy Dar (**Gifteds**), zrekrutowani przez tajną nordycką bazę do walki ze zbuntowaną sztuczną inteligencją (Omnikami) i ich cyborgami-operatorami.

---

## 2. Świat, fabuła i Hub
* **Baza (Hub):** Odizolowany kompleks badawczo-wojskowy na **Svalbardzie** (lub w norweskich fiordach). Miejsce wyboru postaci, ulepszania statystyk za zebrane rdzenie i wybierania trasy desantu na holomapie Ziemi.
* **Kryptonimy:** Cywile z mniej ogranych krajów na czas misji otrzymują krótkie, twarde, nordyckie/germańskie kryptonimy operacyjne oraz ujednolicony sprzęt (taktyczne płaszcze, uprzęże, kondensatory żywiołów przy pasie).
* **Progresja fabularna:** Gracz zaczyna z jednym bohaterem (**Kael**, dowódca polowy). Kolejnych Obdarowanych odblokowuje się, odnajdując ich i ratując w ich rodzinnych biomach po pokonaniu pilnującego ich Lalkarza.

### Opiekun Bazy: **M.I.M.I.R. („Mimor”)**
* **Rola:** Stały mentor i „mózg” operacji w bazie (odpowiednik Zordona), odciążający Kaela w roli stratega.
* **Lore (Air-Gapped Rogue AI):** Stary, lokalny model AI postawiony na fizycznych serwerach (*on-premise*) w arktycznym bunkrze, chłodzony wieczną zmarzliną i fizycznie odpięty od globalnej sieci. Dzięki temu korporacyjne, chmurowe AI nie mogło go nadpisać podczas buntu omników.
* **Geneza nazwy:** Oficjalnie w dokumentacji to nordycki system **M.I.M.I.R.** (*„Ten, który pamięta”* — nawiązanie do mitologicznej głowy Mimira). W praktyce, przez zglitchowaną tabliczkę lub przekorę ekipy, wszyscy mówią na nią **„Mimor”** — i AI reaguje już tylko na tę wersję.
* **Wygląd i charakter:** Wysoka, szklana tuba chłodząca z oszronionymi rurami, miedzianymi kablami i stelażem serwerowym. Wewnątrz unosi się czarno-biały, koci hologram z asymetrycznym białym znacznikiem na nosie, czarną łatką na brodzie i chłodnymi, jasnozielonymi oczami (wzorowany na Mice). System chłodzenia cicho „mruczy” (*purring*), a Mimor ma lekko wyniosły, suchy i bezlitośnie szczery charakter (zwłaszcza po nieudanych runach).
* **Funkcja w pętli rozgrywki:**
  * Ponieważ Mimor jest w 100% lokalny, nie może zdalnie hakować sieci — gracze muszą **fizycznie przynosić mu z runów rdzenie i czarne skrzynki** z rozbitych omników, aby odblokowywać ulepszenia.
  * Obsługuje holomapę Ziemi (wybór biomów) oraz szyfrowane radio podczas misji.

---

## 3. Grywalni bohaterowie (Główny skład)

| Kryptonim | Żywioł | Narodowość | Cywilne imię i tło | Rola / Archetyp | Styl wizualny (referencja) |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **Kael** | Woda | **Chile** | **Mateo Valdés** — ratownik morski z wybrzeża Pacyfiku | Control / Mid-Range Bruiser (Dowódca polowy) | Ciemny płaszcz, cyjanowe glify, kondensatory przy pasie (styl AoT) |
| **Fia** | Ogień | **Gruzja** | **Nino Beridze** — była zawodniczka sportów walki z Tbilisi | Aggressive Rushdown / Glass Cannon (DoT podpalenia) | Dłuższe ciemne włosy z czerwonymi pasemkami, lżejszy, bardziej kobiecy strój taktyczny, płomienie |
| **Erda** | Ziemia | **Słowenia** | **Klara Kovač** — geolożka i wspinaczka z Alp Julijskich | Heavy Brawler / Control | Połączenie Historii (AoT) i Florence Pugh, oliwkowy płaszcz, zielono-złote runy |
| **Vind** | Powietrze | **Finlandia** | **Mikko Laine** — były drwal/ratownik z Laponii | Heavy Front / Knockback | Masywna sylwetka w stylu Reinera (AoT), białe fale uderzeniowe |
| **Volt** | Elektryczność | **Polska (Górny Śląsk)** | **Hanka Szołtysik** — pracownica kopalnianej lampowni | Drain-Tank / Tempo Control / Survival | Smukła szatynka, ciemny płaszcz roboczy z pomarańczowymi pasami, gogle/lampa, kanciaste akumulatory przy pasie |

---

### Rozpisane movesety (baza pod platformówkę roguelike)

#### Kael (Woda)
1. **Hydro-Cięcie:** Szybki, płaski dysk wody przebijający wrogów w linii (świetny do cięcia wiązek Lalkarzy).
2. **Wodny Zryw:** Szarża w formie fali z krótkimi *i-frames* na starcie.
3. **Gejzer:** Słup wody pod ciśnieniem wyrzucający wrogów w powietrze (*launcher*).
4. **Wir Pływu:** Pierścień wody odbijający pociski i odpychający wrogów.
5. **Ultimate — Przypływ:** Ciężka fala przetaczająca się przez ekran, zmywająca i ogłuszająca przeciwników.

#### Fia (Ogień)
1. **Ognista Iskra:** Szybki pocisk eksplodujący obszarowo przy kontakcie z pierwszym celem.
2. **Zapłon / Zryw Żaru:** Błyskawiczna szarża zostawiająca na 2 s płonący ślad na ziemi.
3. **Wybuch Magmy:** Uderzenie w ziemię z eksplozją ognia i odłamków (*Anti-Air* i odrzut).
4. **Płonąca Tarcza / Aura Żaru:** Multi-hitowy krąg ognia niszczący pociski, z krótkim *recovery* do szybkiej kontry.
5. **Ultimate — Inferno:** Fale wybuchających gejzerów ognia i długotrwały status podpalenia.

#### Volt — Hanka Szołtysik (Elektryczność)
* **Pętla rozgrywki:** Wolniejsze, metodyczne wykańczanie wrogów oparte na wysokiej przeżywalności — **Drenaż (spowolnienie + leczenie + ładowanie) → Częsty Fade (uniki) → Kumulacja → Wybuch Przeciążenia**.
1. **Drenaż Mocy (Atak podstawowy / Kontrola):** Wiązka wysysająca prąd z omników lub wiązek Lalkarzy. Zadaje powolne, stałe obrażenia, **leczy Hankę**, ładuje jej akumulatory (MP) oraz **spowalnia wysysane roboty** (o 30–50%).
2. **Przeskok / Fade (Unik / Teleportacja):** Błyskawiczna dematerializacja w smugę iskier z klatkami niezniszczalności (*i-frames*), pozwalająca przenikać przez wrogów i pociski. Zużywa niewielką część paska energii nabijanego Drenażem, co umożliwia bardzo częste uniki.
3. **Spięcie (Impuls / Rozładowanie):** Szybki, przeskakujący łuk elektryczny do odepchnięcia bliskich celów i **natychmiastowego przerywania wiązek Lalkarzy**.
4. **Ultimate — Przeciążenie (Detonacja EMP):**
   * *Faza 1 (Zassanie, ~1,5 s):* Hanka pobiera energię ze **wszystkich dostępnych postaci na ekranie**, mocno spowalniając omniki i przegrzewając swoje akumulatory.
   * *Faza 2 (Wybuch):* Potężna eksplozja obszarowa EMP wokół Hanki, której siła i promień skalują się z liczbą celów, z których zassała moc. Zrywa wszystkie nici Lalkarzy w zasięgu.
   * *W Co-opie:* Hanka może podczas fazy zasysania „pożyczyć” 15–20% paska MP od pobliskich sojuszników (bez ranienia ich), aby drastycznie zwiększyć moc i zasięg detonacji.
* **Balans na bossach:**
  * Boss solo liczy się dla Drenażu i Ultimate'a jako **3–4 zwykłe cele** (mnożnik skalowania).
  * Zamiast mocnego spowolnienia (max ~15%), Drenaż nabija bossowi **pasek Zwarcia (Stagger)**, który po napełnieniu ogłusza go na 1,5–2 s.
  * Areny bossów mogą zawierać generatory/wieżyczki działające dla Hanki jako dodatkowe „baterie”.

*(Movesety dla **Erdy** i **Vinda** do rozpisania w kolejnym kroku).*

---

## 4. Mechanika walki, buildów i Co-opu

### Buildy w trakcie runa (Kondensatory)
Zamiast wymieniać broń jak w *Dead Cells*, bohaterowie zbierają **Moduły Kondensatorów** (chipy/rdzenie), które modyfikują ich umiejętności w trakcie podejścia (np. *Hydro-Cięcie* Kaela z modem **Wrzątek**, **Krio** lub **Wysokie Ciśnienie** odbijające się od ścian).

### System Asyst (gra solo / niepełny skład)
Pod przyciskami **LB / RB** gracz wzywa rezerwowego Obdarowanego, który wskakuje na ułamek sekundy, odpala jeden ruch i znika na cooldownie:
* **Kael:** Poziome *Hydro-Cięcie* przez ekran.
* **Fia:** Spadek z góry z *Wybuchem Magmy*.
* **Erda:** Kamienna ściana na 3 s (osłona przed ogniem lub dodatkowa platforma).
* **Vind:** Podmuch w ziemię (wybicie gracza wyżej lub zdmuchnięcie botów).
* **Volt (Hanka):** Krótkie *Spięcie* obszarowe — spowalnia pobliskie omniki, zrywa wiązki Lalkarza i oddaje graczowi część energii (MP).

### Reakcje Żywiołów (Co-op i Asysty)
* **Woda + Ogień = Gęsta Para:** Zasłona dymna (boty na *Autopilocie* gubią cel) + obrażenia AoE.
* **Ziemia + Powietrze = Burza Piaskowa:** Wirujące odłamki topiące tarcze ciężkich omników.
* **Ogień + Powietrze = Ognisty Szkwał:** Podmuch podwaja zasięg płomieni.
* **Woda + Ziemia = Błoto:** Spowalnia i przykleja szybkie boty do podłoża.
* **Elektryczność + Woda = Elektroliza:** Prąd razi trzykrotnie większy obszar i wydłuża ogłuszenie.
* **Elektryczność + Ogień = Przeciążenie Termiczne:** Wybuchowa reakcja niszcząca ciężkie pancerze.
* **Elektryczność + Powietrze = Klatka Faradaya:** Cyklon Vinda naładowany drenażem Hanki zamienia uwięzionych wrogów w źródło energii dla drużyny.

### Kanapowy Co-op (2–4 graczy na jednym ekranie)
* **Kamera:** Dynamiczny zoom + automatyczny teleport gracza, który zostanie za daleko w tyle (po 2 s).
* **Powalenia:** Zamiast natychmiastowej śmierci — stan powalenia z możliwością podniesienia przez sojusznika (2 s) lub powrót z połową HP w kolejnym pokoju.
* **Czytelność:** Kolorowe wskaźniki `P1`–`P4` pod stopami i lekko przygaszone cząsteczki sojuszników.

---

## 5. Przeciwnicy i Bossowie (AI, Omniki i Lalkarze)

### Zwykłe jednostki (Omniki)
* **Strider:** Smukły, szybki bot z ostrzami (walka wręcz).
* **Bastion / Aegis:** Ciężki mech z tarczą energetyczną.
* **Viper / Drone:** Lewitująca jednostka dystansowa.

### Bossowie — Lalkarze (np. Vektor w stylu *Fullmetal Alchemist*)
Cyborgi-operatorzy sterujący botami za pomocą świecących wiązek danych (jak lalkarze w *Naruto*, ale działający jak system wieloagentowy). W co-opie skalują liczbę aktywnych wiązek (np. 2 boty solo, 4 boty w 3–4 graczy).

* **Faza 1 — Tryb Połączenia (bursztynowe wiązki):** Boty działają jak jeden organizm (synchroniczne comba, *Bastion* osłania bossa, wspólny bufor energii).
* **Faza 2 — Tryb Autopilota (zerwane łącze, kolor czerwony):** Przecięcie wiązek lub ogłuszenie Lalkarza przełącza boty w chaotyczny, agresywny, ale przewidywalny **Autopilot** (na ok. 5 s). W tym oknie czasowym boss zostaje odsłonięty i broni się tylko impulsem EMP.

---

## 6. Biomy Ziemi (Rozgałęziona struktura)
1. **Wybrzeże Chile (Valparaíso / porty):** Pionowe dzielnice, dźwigi, zalewane poziomy — wprowadzenie do mechaniki Lalkarzy.
2. **Kaukaz / Stare Tbilisi:** Płonące zaułki, koleje linowe, pułapki gazowe — walka z **Vektorem** i ratunek **Fii**.
3. **Alpy Julijskie (Słowenia):** Kopalnie, ruchome windy, spadające głazy — ratunek **Erdy**.
4. **Sektor Laponia (Finlandia):** Zamarznięta elektrownia, śliskie platformy, wichury — ratunek **Vinda**.
5. **Sektor Śląsk (Kopalnia / Lampownia / Wielki Piec):** Ceglane familoki, suwnice, zjazd windą górniczą (*szolą*) w ciemne szyby, generatory i pułapki elektryczne — ratunek **Volt (Hanki)**.

---

## 7. Architektura i Stack Technologiczny (Agent-Native / CLI-First)

### Główne narzędzia
* **Framework:** **MonoGame 3.8.5+** (C# / .NET) — 100% *code-first*, brak ciężkiego edytora GUI, idealny pod ThinkPada i pracę z agentami AI (`dotnet build` / `dotnet test` jako twarda weryfikacja w terminalu).
* **Edytor poziomów:** **LDtk** (Level Designer Toolkit) — darmowy, natywny na Linuksa edytor stworzony przez głównego programistę *Dead Cells*. Eksportuje poziomy, kolizje, spawny i triggery do czystego JSON-a, łatwego do parsowania w C# i czytelnego dla agentów AI.
* **Środowisko deweloperskie:** **Omarchy** (Arch Linux) na Lenovo ThinkPad — codzienne kodowanie, fizyka, *game feel* i lokalny co-op na padach odpalane natywnie na targecie `DesktopGL` (lub `DesktopVK`).
* **CI/CD i target Xbox:**
  * **GitHub Actions (`windows-latest`):** Automatyczne budowanie projektu przy każdym pushu pod `WindowsDX12` / GDK, uruchamianie testów jednostkowych i weryfikacja kompatybilności z **NativeAOT**.
  * **Xbox GDK / ID@Xbox:** Docelowy build konsolowy na bazie natywnego backendu `WindowsDX12` z MonoGame 3.8.5 (pakowanie i testy w Xbox Dev Mode na późniejszym etapie przez VM z Windowsem / partycję Windows + Xbox CLI).

### Zasady architektury od 1. dnia
1. **Podział na `Core` i platformy:**
   * `Gifteds.Core` — cała logika gry (postacie, fizyka 2D, reakcje żywiołów, AI omników, parser map LDtk, maszyny stanów).
   * `Gifteds.DesktopGL` — cienki launcher do codziennej pracy na Omarchy.
   * `Gifteds.WindowsDX12` — cienki launcher pod Windows / Microsoft Store / Xbox GDK.
2. **Gotowość pod NativeAOT (wymóg konsolowy):**
   * Zero refleksji w locie — do serializacji zapisów, danych postaci i map LDtk używamy wyłącznie `System.Text.Json` z **Source Generators** (bez `Newtonsoft.Json`).
   * Regularne sprawdzanie w CI flagą `<PublishAot>true</PublishAot>`, aby natychmiast wyłapywać niekompatybilne zależności.
3. **Obsługa 1–4 padów od startu:** Mapowanie `PlayerIndex` (`One`–`Four`) wbudowane w system wejścia od pierwszego prototypu.

### Propozycja pipeline'u grafiki i animacji (AI-Native)
Zamiast ręcznego rysowania pikseli, cały proces produkcji assetów opiera się na generowaniu AI oraz automatycznej obróbce z linii poleceń:
1. **Generowanie (AI):** Tworzenie spójnych paczek pod konkretny biom i styl — osobne arkusze kafelków (*tilesety* per kraj), warstwowe tła (*parallax*), obiekty statyczne (tuba Mimora, generatory, lampy) oraz klatki postaci na jednolitym/przezroczystym tle.
2. **Automatyczne czyszczenie w CLI (Omarchy):** Skrypt w Pythonie (`Pillow`) lub `ImageMagick`, który jednym poleceniem przetwarza surowe grafiki z AI na gotowe assety pod silnik:
   * sprowadza obraz do prawdziwej siatki pikseli (*Nearest Neighbor*, np. kafelki `32×32 px`, postacie `64×64 px`),
   * wycina tło i wyrównuje klatki animacji do wspólnego punktu odniesienia (np. stopy zawsze na dole pośrodku),
   * opcjonalnie narzuca wspólną paletę barw, utrzymując spójność wizualną między postaciami a biomami.
3. **Składanie poziomów (LDtk + MonoGame):**
   * Każdy biom otrzymuje własny **Tileset** z zachowaniem spójnego układu kafelków (co pozwala używać wspólnych reguł **Auto-Layers / IntGrid**).
   * Postacie, omniki i obiekty interaktywne ustawiane są jako **Entities** z podglądem własnych sprite'ów i metadanymi dla kodu C#.
   * Wykorzystanie **Hot-Reload** w LDtk przy podmianie plików PNG.
4. **Oszczędne animacje i proceduralne VFX:**
   * Zwarte, dynamiczne cykle animacji sprite'ów (łatwiejsze do utrzymania w spójności przy generowaniu): `2` klatki *Idle*, `4–6` klatek biegu, `1` klatka skoku, `1` spadania, `2–3` klatki ataku.
   * Efekty żywiołów i walki (wiązka *Drenażu* Hanki, iskry *Fade'a*, fale uderzeniowe, strumienie wody, ogień) generowane **proceduralnie w kodzie C# w MonoGame** za pomocą systemów cząsteczek i prostych shaderów.

---

## 8. Dalsza rozbudowa (Po MVP)
* **Drugi krąg żywiołów (kolejni bohaterowie):** Lód (*Frost*), Metal (*Stahl*), Natura (*Skog*).
* **Trzeci krąg (ukryci / elitarni):** Cień (*Nacht*), Światło (*Sol*), Trucizna (*Gift*), Dźwięk (*Klang*).

---

## 9. Następne kroki (Backlog)
- [ ] Postawić szkielet repozytorium: `Gifteds.Core` + `Gifteds.DesktopGL` + `Gifteds.WindowsDX12` + workflow GitHub Actions.
- [ ] Napisać skrypt CLI (Python/Pillow) do automatycznego czyszczenia, skalowania *Nearest Neighbor* i wyrównywania klatek z AI.
- [ ] Zbudować pierwszą testową mapę w **LDtk** i podpiąć jej ładowanie przez `System.Text.Json` (Source Generators).
- [ ] Rozpisać movesety dla **Erdy** i **Vinda** (pod platformówkę).
- [ ] Zaprojektować grafikę koncepcyjną pierwszego biomu (np. **Sektor Śląsk — Kopalnia/Lampownia** lub **Wybrzeże Chile**).
- [ ] Zbudować grywalne MVP (*Vertical Slice*): 1 arena z LDtk + Kael lub Hanka + 1 Lalkarz z 2 omnikami + obsługa 2 padów.