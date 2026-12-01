(() => {
  "use strict";
  const config = JSON.parse(document.getElementById("config").textContent);
  const estado = document.getElementById("estado");
  const mapa = L.map("mapa", { maxZoom: 19, minZoom: 3, maxBounds: [[-85.05, -180], [85.05, 180]] });
  // Extensión nacional publicada por el Ministerio de Medio Ambiente (Primera Comunicación Nacional, p. 39 del PDF).
  if (config.inicial) mapa.setView(config.inicial, 16);
  else mapa.fitBounds([[17 + 36 / 60, -72], [19 + 58 / 60, -(68 + 17 / 60)]], { padding: [16, 16] });
  let vistaInteractuada = false;
  mapa.on("dragstart zoomstart", () => { vistaInteractuada = true; });
  mapa.getContainer().addEventListener("pointerdown", () => { vistaInteractuada = true; });
  mapa.attributionControl.setPrefix(false);
  const capa = L.tileLayer("https://tile.openstreetmap.org/{z}/{x}/{y}.png", {
    noWrap: true, keepBuffer: 0,
    attribution: '© <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors'
  });
  let marcador = null;
  let cambioRemoto = null;
  let mapaSinTeselas = true;
  let cargandoTeselas = config.internet;

  function actualizarEstado() {
    if (mapaSinTeselas) marcador?.dragging?.disable();
    else marcador?.dragging?.enable();
    estado.textContent = cargandoTeselas && mapaSinTeselas ? "Cargando mapa…"
      : mapaSinTeselas
      ? "Mapa base no disponible. Puedes usar el GPS o continuar con la referencia."
      : marcador ? "Arrastra el marcador para ajustar la ubicación." : "Toca el mapa para elegir un punto.";
  }

  function colocar(latitud, longitud, centrar) {
    if (!Number.isFinite(latitud) || !Number.isFinite(longitud) ||
        Math.abs(latitud) > 90 || Math.abs(longitud) > 180)
      return false;

    const punto = [latitud, longitud];
    if (marcador) {
      marcador.setLatLng(punto);
    } else {
      const icono = L.divIcon({className:"punto-recogida", iconSize:[26,26], iconAnchor:[13,13]});
      marcador = L.marker(punto, {icon:icono, draggable:true, title:"Punto de recogida"}).addTo(mapa);
      marcador.on("dragend", () => {
        cambioRemoto = null;
        const posicion = marcador.getLatLng().wrap();
        marcador.setLatLng(posicion);
        actualizarEstado();
      });
    }
    if (centrar) mapa.setView(punto, 16);
    actualizarEstado();
    return true;
  }

  function detectarTeselas() {
    const vista = mapa.getContainer().getBoundingClientRect();
    const visibles = Array.from(capa.getContainer()?.querySelectorAll(".leaflet-tile-loaded") || []);
    mapaSinTeselas = !visibles.some(tesela => {
      const area = tesela.getBoundingClientRect();
      return area.left < vista.right && area.right > vista.left &&
        area.top < vista.bottom && area.bottom > vista.top;
    });
    actualizarEstado();
  }
  capa.on("loading", () => { cargandoTeselas = true; detectarTeselas(); });
  capa.on("load", () => { cargandoTeselas = false; detectarTeselas(); });
  capa.on("tileload", () => { mapaSinTeselas = false; actualizarEstado(); });
  mapa.on("moveend", detectarTeselas);
  if (config.internet) capa.addTo(mapa);
  else L.control.attribution({position:"bottomright",prefix:false})
    .addAttribution('© <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors').addTo(mapa);

  mapa.on("click", evento => {
    if (mapaSinTeselas) return;
    cambioRemoto = null;
    const punto = evento.latlng.wrap();
    colocar(punto.lat, punto.lng, false);
  });

  if (config.inicial) colocar(...config.inicial, false);
  actualizarEstado();
  const leer = () => marcador ? config.sesion + "|" + marcador.getLatLng().lat + "|" + marcador.getLatLng().lng : "";
  function restaurar(id) {
    if (cambioRemoto?.id !== id) return;
    const anterior = cambioRemoto.anterior;
    cambioRemoto = null;
    if (anterior) colocar(anterior.lat, anterior.lng, true);
    else {
      marcador?.remove();
      marcador = null;
      actualizarEstado();
    }
  }
  window.ecoruta = Object.freeze({
    sesion: config.sesion,
    encuadrar: (latitud, longitud, zoom, limites) => {
      if (vistaInteractuada || marcador || config.inicial) return false;
      if (limites) {
        mapa.fitBounds([[limites[1], limites[0]], [limites[3], limites[2]]], { padding: [18, 18], maxZoom: zoom });
      } else {
        mapa.setView([latitud, longitud], zoom);
      }
      return true;
    },
    colocar: (id, latitud, longitud, vence) => {
      if (Date.now() >= vence) return "";
      cambioRemoto = { id, anterior: marcador?.getLatLng() };
      try {
        if (colocar(latitud, longitud, true)) return leer();
      } catch {}
      restaurar(id);
      return "";
    },
    restaurar,
    leer
  });
})();
