(() => {
  "use strict";

  // ---------- Mapa: CRS.Simple, współrzędne lokalne w metrach (x na wschód, y na północ) ----------
  const map = L.map("map", {
    crs: L.CRS.Simple,
    minZoom: -3,
    maxZoom: 3,
    zoomSnap: 0.25,
    attributionControl: false,
  });

  const layers = {
    buildings: L.layerGroup().addTo(map),
    entrances: L.layerGroup().addTo(map),
    results: L.layerGroup().addTo(map),
  };

  // Leaflet przyjmuje [lat, lng] = [y, x].
  const toLatLng = ([x, y]) => [y, x];

  const state = {
    places: [],
    entrancesById: new Map(),
    results: [],
    markers: [],
    activeIndex: -1,
  };

  // ---------- Pomocnicze: budowanie DOM bez innerHTML (tekst od użytkownika i z API) ----------
  function el(tag, props = {}, children = []) {
    const node = document.createElement(tag);
    for (const [key, value] of Object.entries(props)) {
      if (key === "class") node.className = value;
      else if (key === "text") node.textContent = value;
      else if (key.startsWith("on")) node.addEventListener(key.slice(2), value);
      else node.setAttribute(key, value);
    }
    for (const child of [].concat(children)) {
      if (child) node.append(child);
    }
    return node;
  }

  const statusEl = document.getElementById("status");
  const requirementsEl = document.getElementById("requirements");
  const resultsEl = document.getElementById("results");
  const formEl = document.getElementById("search-form");
  const queryEl = document.getElementById("query");
  const submitEl = document.getElementById("submit");

  function setStatus(text, isError = false) {
    statusEl.textContent = text;
    statusEl.classList.toggle("error", isError);
  }

  // ---------- Dane kampusu ----------
  async function loadCampus() {
    const response = await fetch("api/campus");
    if (!response.ok) throw new Error(`Nie udało się wczytać danych kampusu (HTTP ${response.status}).`);
    const data = await response.json();

    for (const building of data.buildings) {
      if (building.outline.length === 0) continue;
      const polygon = L.polygon(building.outline.map(toLatLng), {
        color: getCss("--building"),
        weight: 1,
        fillColor: getCss("--building"),
        fillOpacity: 0.35,
      }).bindTooltip(building.name, { sticky: true });
      layers.buildings.addLayer(polygon);
    }

    for (const entrance of data.entrances) {
      state.entrancesById.set(entrance.id, entrance);
      const marker = L.circleMarker(toLatLng([entrance.x, entrance.y]), {
        radius: 4,
        color: getCss("--entrance"),
        fillColor: getCss("--entrance"),
        fillOpacity: 1,
        weight: 1,
      }).bindTooltip(`${entrance.name} (${entrance.buildingId})`);
      layers.entrances.addLayer(marker);
    }

    state.places = data.places;

    const bounds = L.latLngBounds(
      data.entrances.map(e => toLatLng([e.x, e.y]))
        .concat(data.buildings.flatMap(b => b.outline.map(toLatLng))));
    map.fitBounds(bounds, { padding: [24, 24] });
  }

  function getCss(name) {
    return getComputedStyle(document.documentElement).getPropertyValue(name).trim() || "#888";
  }

  // ---------- Wyszukiwanie ----------
  async function search(query) {
    submitEl.disabled = true;
    setStatus("Liczę podobieństwo do opisów miejsc…");
    requirementsEl.hidden = true;
    resultsEl.replaceChildren();
    clearResultMarkers();

    try {
      const response = await fetch("api/search", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ query }),
      });
      const data = await response.json().catch(() => ({}));

      if (!response.ok) {
        const message = response.status === 503
          ? `${data.error || "Ollama jest niedostępna."} Uruchom Ollamę i spróbuj ponownie.`
          : (data.error || `Błąd serwera (HTTP ${response.status}).`);
        setStatus(message, true);
        return;
      }

      renderRequirements(data.requirements);

      if (data.noCandidates) {
        setStatus(data.message, true);
        return;
      }

      setStatus(`Pokazuję ${data.results.length} najlepsze dopasowania. Najlepsze jest zaznaczone na mapie.`);
      state.results = data.results;
      renderResults(data.results);
      showResultsOnMap(data.results);
      focusResult(0);
    } catch (error) {
      setStatus(`Nie udało się wysłać zapytania: ${error.message}`, true);
    } finally {
      submitEl.disabled = false;
    }
  }

  function renderRequirements(requirements) {
    if (!requirements || requirements.length === 0) return;
    requirementsEl.hidden = false;
    requirementsEl.textContent = `Wymagania konieczne (filtr danych): ${requirements.join(", ")}.`;
  }

  function renderResults(results) {
    resultsEl.replaceChildren(...results.map((r, i) => {
      const p = r.place;
      return el("li", {
        class: "result",
        tabindex: "0",
        "data-index": String(i),
        onclick: () => focusResult(i),
        onkeydown: (e) => { if (e.key === "Enter" || e.key === " ") { e.preventDefault(); focusResult(i); } },
      }, [
        el("div", { class: "result-head" }, [
          el("span", { class: "result-name", text: `${r.rank}. ${p.name}` }),
          el("span", { class: "result-sim", text: `podobieństwo ${r.similarity.toFixed(3)}` }),
        ]),
        el("div", { class: "result-loc", text: `${p.buildingName}, ${p.entranceName}` }),
        el("div", { class: "flags" }, [
          flag("cisza", p.quiet),
          flag("jedzenie i napoje", p.food),
          flag("wejście bez schodów", p.stepFreeEntrance),
        ]),
        el("p", { class: "result-desc", text: p.description }),
        el("button", {
          type: "button",
          class: "result-show",
          text: "Pokaż wejście na mapie",
          onclick: (e) => { e.stopPropagation(); focusResult(i); },
        }),
      ]);
    }));
  }

  function flag(label, value) {
    return el("span", { class: `flag ${value ? "yes" : ""}`, text: `${label}: ${value ? "tak" : "nie"}` });
  }

  function clearResultMarkers() {
    layers.results.clearLayers();
    state.markers = [];
    state.activeIndex = -1;
  }

  function showResultsOnMap(results) {
    clearResultMarkers();
    results.forEach((r, i) => {
      const e = state.entrancesById.get(r.place.entranceId);
      if (!e) return;
      const marker = L.marker(toLatLng([e.x, e.y]), {
        icon: L.divIcon({
          className: "",
          html: `<div class="num-marker is-result">${r.rank}</div>`,
          iconSize: [26, 26],
          iconAnchor: [13, 13],
        }),
        keyboard: false,
      }).bindTooltip(`${r.place.name}: ${r.place.entranceName}`);
      marker.on("click", () => focusResult(i));
      layers.results.addLayer(marker);
      state.markers[i] = marker;
    });
  }

  // Wybrany wynik: wyróżniony marker i kartka w liście, plus przybliżenie do wejścia.
  function focusResult(index) {
    const r = state.results[index];
    if (!r) return;
    const e = state.entrancesById.get(r.place.entranceId);

    if (state.activeIndex >= 0 && state.markers[state.activeIndex]) {
      setMarkerStyle(state.activeIndex, false);
    }
    state.activeIndex = index;
    setMarkerStyle(index, true);

    resultsEl.querySelectorAll(".result").forEach((node, i) => {
      node.classList.toggle("active", i === index);
    });
    const card = resultsEl.querySelector(`[data-index="${index}"]`);
    card?.scrollIntoView({ block: "nearest" });

    if (e) map.setView(toLatLng([e.x, e.y]), Math.max(map.getZoom(), 1), { animate: true });
    state.markers[index]?.openTooltip();
  }

  function setMarkerStyle(index, active) {
    const marker = state.markers[index];
    if (!marker) return;
    const rank = state.results[index].rank;
    marker.setIcon(L.divIcon({
      className: "",
      html: `<div class="num-marker ${active ? "is-active" : "is-result"}">${rank}</div>`,
      iconSize: [26, 26],
      iconAnchor: [13, 13],
    }));
  }

  // ---------- Zdarzenia ----------
  formEl.addEventListener("submit", (e) => {
    e.preventDefault();
    const query = queryEl.value.trim();
    if (!query) {
      setStatus("Opisz, czego szukasz.", true);
      return;
    }
    search(query);
  });

  document.querySelectorAll(".chip").forEach((chip) => {
    chip.addEventListener("click", () => {
      queryEl.value = chip.dataset.query;
      formEl.requestSubmit();
    });
  });

  // ---------- Start ----------
  loadCampus().catch((error) => setStatus(error.message, true));
})();
