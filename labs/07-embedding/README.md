# Tup Żak — wyszukiwanie miejsc przez embeddingi

Student opisuje potrzebę własnymi słowami, bez znajomości nazw budynków:

> „Mam godzinę do zajęć. Szukam spokojnego miejsca, w którym mogę się pouczyć i napić kawy”.

Aplikacja pokazuje trzy najlepiej pasujące miejsca, ich wejścia na mapie kampusu oraz uzasadnienie oparte na zapisanych danych.

Model nie prowadzi rozmowy ani nie pisze odpowiedzi. Model embeddingowy zamienia opisy miejsc i pytanie na wektory, a kod C# liczy podobieństwo i sortuje wyniki. Integracja z agentem (narzędzie `SearchCampusPlaces`) jest rozszerzeniem, którego jeszcze nie ma.

## Wymagania

- .NET SDK 10
- [Ollama](https://ollama.com) z modelem embeddingowym:

```bash
ollama pull embeddinggemma
ollama serve            # jeśli Ollama nie działa jako usługa
```

## Uruchomienie

Z katalogu `labs/07-embedding`:

```bash
dotnet run --project src/TupZak.Embedding
```

Otwórz <http://localhost:5155>. Po lewej stronie wpisujesz potrzebę albo klikasz przykładowe pytanie, po prawej widzisz mapę. Wyniki są numerowane na mapie, a wybrany wynik jest czerwony i przybliżony do wejścia.

Testy:

```bash
dotnet test TupZak.Embedding.slnx
```

Konfiguracja przez zmienne środowiskowe (wartości domyślne w nawiasach):

| Zmienna | Znaczenie |
|---|---|
| `TUPZAK_OLLAMA_URL` | adres Ollamy (`http://localhost:11434`) |
| `TUPZAK_EMBEDDING_MODEL` | model embeddingowy (`embeddinggemma`) |
| `TUPZAK_DATA_DIR` | katalog danych (domyślnie szukany w górę od bieżącego katalogu i katalogu programu) |
| `ASPNETCORE_URLS` | adres serwera (`http://localhost:5155`) |

## API

| Endpoint | Co zwraca |
|---|---|
| `GET /api/campus` | budynki (obrysy), wejścia (współrzędne) i miejsca |
| `POST /api/search` z `{"query": "..."}` | ranking top 3, wymagania konieczne, komunikaty |

Przykład:

```bash
curl -X POST localhost:5155/api/search -H 'Content-Type: application/json' \
  -d '{"query":"Chcę coś zjeść między zajęciami."}'
```

Błąd Ollamy zwraca HTTP 503 z komunikatem, a brak miejsc spełniających wymaganie zwraca `noCandidates: true`.

## Dane

| Plik | Zawartość |
|---|---|
| `data/campus-places.json` | **fikcyjne** miejsca: identyfikator, nazwa, `buildingId`, `entranceId`, opis, słowa kluczowe, udogodnienia oraz flagi `quiet`, `food`, `stepFreeEntrance` |
| `data/building-a/b/c.geojson` | budynki i wejścia (współrzędne w metrach, lokalny układ) |
| `data/place-embeddings.json` | cache embeddingów opisów; powstaje automatycznie, nie jest w repozytorium |

Przy starcie aplikacja sprawdza spójność danych: unikalne identyfikatory, istniejące budynki i wejścia oraz to, czy wejście należy do budynku miejsca. Niespójne dane zatrzymują start z listą błędów.

## Jak to działa

```text
pytanie ──► filtr wymagań (dane) ──► kandydaci ──┐
                                                  ├─► cosinus ──► top 3
pytanie ──► embeddinggemma ──► wektor pytania ───┘        ▲
                                                          │
miejsca ──► opis ──► embeddinggemma ──► cache (wektory) ──┘
            (raz, przy pierwszym wyszukiwaniu)
```

1. **Wymagania konieczne są filtrem na danych.** Jeśli pytanie zawiera „bez schodów”, „wózek” lub podobne słowa, odrzucamy miejsca z `stepFreeEntrance: false` *przed* rankingiem. Podobieństwo nie gwarantuje spełnienia twardego wymagania.
2. **Embeddingi miejsc są liczone raz** i zapisywane w `data/place-embeddings.json`. Przy zmianie opisu liczony jest tylko ten wpis (skrót SHA-256 tekstu).
3. **Pytanie** dostaje wektor tym samym modelem.
4. **Ranking** to podobieństwo cosinusowe, malejąco, top 3. Przy remisie decyduje identyfikator.
5. **Uzasadnienie** pochodzi wyłącznie z pól zapisanych w danych (cisza, jedzenie, wejście bez schodów) i z opisu miejsca.

Prefiksy tekstów (`task: search result | query: …` dla pytania, `title: … | text: …` dla dokumentu) są zgodne z kartą modelu EmbeddingGemma.

### O wyniku podobieństwa

Wynik (np. `0.594`) mierzy zgodność znaczenia tekstów. **Nie jest prawdopodobieństwem, że miejsce jest dobrym wyborem.** Różnice rzędu kilku setnych nie mają większego znaczenia, a wartości zależą od modelu. Dlatego UI pokazuje je z dopiskiem i nie zamienia ich na procenty.

## Przykładowy wynik (rzeczywiste uruchomienie)

**Pytanie:** „Gdzie mogę w ciszy przygotować się do egzaminu?”

| # | Miejsce | Podobieństwo | Wejście |
|---|---|---|---|
| 1 | Czytelnia | 0.594 | Budynek A, Wejście A2 |
| 2 | Strefa nauki w holu | 0.477 | Budynek C, Wejście C2 |
| 3 | Dziedziniec | 0.432 | Budynek B, Wejście B4 |

**Pytanie:** „Szukam miejsca do nauki z wejściem bez schodów”

Filtr „wejście bez schodów” usuwa Kawiarnię (`stepFreeEntrance: false`). Pozostałe miejsca są rankingowane po podobieństwie: Strefa nauki w holu (0.554), Czytelnia (0.479), Dziedziniec (0.457). Stołówka przechodzi filtr, ale nie mieści się w top 3.

Dlaczego model tak ocenia, nie wynika wprost z danych. To właściwość modelu, a nie ręcznie ustalona reguła.

## Pytanie do omówienia: embeddingi a ręcznie przygotowane wektory cech

Można też opisać każde miejsce wektorem ręcznie wybranych cech (np. `[cisza, jedzenie, wejście bez schodów, odległość]`) i porównywać je odległością lub cosinusem. Różnice są następujące.

- **Wyjaśnialność.** Cechy ręczne są czytelne: wiadomo, co znaczy każda współrzędna. Wektor embeddingu to 768 liczb bez bezpośredniego znaczenia.
- **Kto decyduje o znaczeniu.** Przy cechach ręcznych autor wybiera, co się liczy, i ustala wagi. Embedding uczy się znaczenia z tekstu, więc „zjeść” trafia do „stołówki” i „przekąsek”, mimo że nie ma wspólnej cechy.
- **Pokrycie słownictwa.** Ręczne cechy działają tylko dla pojęć, które przewidziano. Pytanie „gdzie zrobić pranie?” nie ma dla nich żadnej cechy. Embedding poradzi sobie z dowolnym tekstem, choć nie zawsze trafnie.
- **Twarde ograniczenia.** Cecha „wejście bez schodów” to 0 lub 1 i nie powinna być mieszana z podobieństwem. Dlatego w tym labie wymagania są filtrem na danych.
- **Koszt i stabilność.** Cechy ręczne nie wymagają modelu ani Ollamy. Wyniki embeddingów zależą od modelu: zmiana modelu wymaga przeliczenia cache, a część różnic w podobieństwie to szum.
- **Kalibracja.** Ani jedna, ani druga metoda nie daje prawdopodobieństwa. W obu przypadkach wynik to kolejność.

Wniosek: embeddingi nadają się do wyszukiwania po znaczeniu opisu, a cechy ręczne do reguł, które muszą być jednoznaczne i łatwe do sprawdzenia. W praktyce łączy się oba podejścia, jak w tym labie.

## Dane fikcyjne

Miejsca w `data/campus-places.json` i ich flagi są wymyślone na potrzeby laboratorium. Budynki i wejścia pochodzą z kopii danych z labu 05.

## Rozszerzenie: agent z narzędziem `SearchCampusPlaces`

Kolejny krok, jeszcze niezrealizowany. Agent (z modelem do rozmowy, np. z labu 03) dostanie narzędzie `SearchCampusPlaces`, które wywołuje `PlaceSearch.SearchAsync` i zwraca ten sam ranking. Następnie z danych GeoJSON pokaże wejście, a w razie potrzeby trasę. Warstwa wyszukiwania nie wymaga zmian.

## Struktura

```text
07-embedding/
├── README.md
├── TupZak.Embedding.slnx
├── data/                              dane fikcyjne i GeoJSON budynków
├── src/TupZak.Embedding/
│   ├── Program.cs                     start serwera UI
│   ├── Web/WebHost.cs                 API (/api/campus, /api/search)
│   ├── wwwroot/                       strona z mapą (Leaflet, lokalnie)
│   ├── Models/                        Place, CampusMap (GeoJSON)
│   └── Services/                      AppSettings, PlaceRepository, OllamaEmbeddingClient,
│                                      PlaceEmbeddingStore, PlaceFilter, PlaceSearch,
│                                      PlaceSearchService, VectorMath
└── tests/TupZak.Embedding.Tests/      testy: cosinus, filtr, ranking, cache, błędy
```
