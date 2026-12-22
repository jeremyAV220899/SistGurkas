/* Política individual: el reloj del navegador es informativo; el servidor autoriza. */
(() => {
    'use strict';
    const modal = document.getElementById('sgSesionModal');
    const logout = document.getElementById('sgLogoutForm');
    if (!modal || !logout || !window.bootstrap?.Modal) return;
    const token = logout.querySelector('input[name="__RequestVerificationToken"]')?.value;
    const contador = document.getElementById('sgSesionContador');
    const error = document.getElementById('sgSesionError');
    const continuar = document.getElementById('sgSesionContinuar');
    const salir = document.getElementById('sgSesionSalir');
    if (!token || !contador || !error || !continuar || !salir || !modal.dataset.estado || !modal.dataset.actividad || !modal.dataset.login) return;
    const dialogo = bootstrap.Modal.getOrCreateInstance(modal, {backdrop:'static', keyboard:false});
    let limite = null, vencimiento = null, aviso = 60, ocupado = false, terminado = false, advertencia = false;
    let ultimoEnvio = -Infinity, ultimoEstado = -Infinity, ultimoEvento = -Infinity;
    const reloj = () => performance.now();
    const mostrarError = texto => { error.textContent = texto; error.classList.toggle('d-none', !texto); };
    function finalizar() {
        if (terminado) return;
        terminado = true;
        window.clearInterval(tick);
        // El servidor ya rechazó la sesión; no registrar un LOGOUT manual ficticio.
        window.alert('Tu sesión ya no está disponible. Vuelve a iniciar sesión.');
        window.location.replace(modal.dataset.login);
    }
    function ocultar() {
        if (!advertencia) return;
        advertencia = false;
        dialogo.hide();
        mostrarError('');
    }
    function pintar() {
        if (terminado || limite === null) return;
        if (limite === 0) { ocultar(); return; }
        const restante = Math.max(0, Math.ceil((vencimiento - reloj()) / 1000));
        if (restante <= aviso) {
            contador.textContent = `${Math.floor(restante/60)}:${String(restante%60).padStart(2,'0')}`;
            if (!advertencia) { advertencia = true; dialogo.show(); }
            if (restante === 0 && !ocupado && reloj()-ultimoEstado>=1000) consultar(false);
        } else ocultar();
    }
    async function consultar(actividad, explicita = false) {
        if (ocupado || terminado) return;
        ocupado = true;
        if (actividad) ultimoEnvio = reloj();
        ultimoEstado = reloj();
        if (explicita) { continuar.disabled = true; mostrarError(''); }
        try {
            const options = {credentials:'same-origin', cache:'no-store', headers:{'X-Requested-With':'XMLHttpRequest','Accept':'application/json'}};
            if (actividad) {
                options.method='POST';
                options.body=new URLSearchParams({__RequestVerificationToken:token});
            }
            const respuesta = await fetch(actividad?modal.dataset.actividad:modal.dataset.estado, options);
            if (respuesta.redirected || respuesta.status===401 || respuesta.status===403) { finalizar(); return; }
            if (!respuesta.ok || !(respuesta.headers.get('content-type')||'').includes('application/json')) throw new Error('No se pudo verificar la sesión.');
            const estado = await respuesta.json();
            if (![0,60,90,120,180].includes(estado.limiteMinutos) || !Number.isInteger(estado.restanteSegundos) ||
                (estado.limiteMinutos===0 ? estado.restanteSegundos!==-1 : estado.restanteSegundos<0 || estado.avisoSegundos!==60)) throw new Error('Respuesta de sesión inválida.');
            limite = estado.limiteMinutos;
            aviso = estado.avisoSegundos;
            vencimiento = reloj() + Math.max(0,estado.restanteSegundos)*1000;
            mostrarError('');
            pintar();
        } catch (_) {
            // Un error de red no equivale a expiración ni renueva el tiempo.
            if (advertencia || explicita) mostrarError('No se pudo verificar la sesión. Reintenta cuando se restablezca la conexión.');
        } finally { ocupado=false; if(explicita)continuar.disabled=false; }
    }
    function actividadReal(evento) {
        if (!evento.isTrusted || document.hidden || advertencia || terminado) return;
        ultimoEvento = reloj();
        if (!ocupado && ultimoEvento-ultimoEnvio>=15000) consultar(true);
    }
    ['pointerdown','pointermove','keydown','wheel','touchstart','input'].forEach(tipo=>document.addEventListener(tipo,actividadReal,{passive:true,capture:true}));
    continuar.addEventListener('click',()=>consultar(true,true));
    salir.addEventListener('click',()=>logout.requestSubmit());
    document.addEventListener('visibilitychange',()=>{if(!document.hidden)consultar(false);});
    window.addEventListener('pageshow',()=>consultar(false));
    const tick=window.setInterval(()=>{
        if(terminado)return;
        pintar();
        if(ocupado)return;
        // Una interacción reciente puede haber ocurrido durante una petición previa.
        if(!advertencia && !document.hidden && ultimoEvento>ultimoEnvio && reloj()-ultimoEvento<15000 && reloj()-ultimoEnvio>=15000) consultar(true);
        else if(reloj()-ultimoEstado>=10000) consultar(false);
    },1000);
    consultar(false);
})();
