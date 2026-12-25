// Comportamientos declarativos reutilizables. Se usan atributos data-* en lugar de
// manejadores inline porque la Content-Security-Policy no permite scripts en línea.

// <form data-confirm="¿Seguro?">: pide confirmación antes de enviar.
document.addEventListener('submit', (event) => {
    const message = event.target.dataset.confirm;
    if (message && !window.confirm(message)) {
        event.preventDefault();
    }
});

// <button data-print>: abre el diálogo de impresión.
document.addEventListener('click', (event) => {
    if (event.target.closest('[data-print]')) {
        window.print();
    }
});

// Bootstrap 5.1.0 cierra el menú desplegable con Escape, pero si el foco estaba en una de
// sus opciones lo deja en <body>: se devuelve al botón que abrió el menú.
document.addEventListener('keydown', (event) => {
    if (event.key !== 'Escape') {
        return;
    }
    const menu = event.target.closest?.('.dropdown-menu');
    const toggle = menu?.parentElement.querySelector('[data-bs-toggle="dropdown"]');
    if (toggle) {
        setTimeout(() => {
            const active = document.activeElement;
            if (!menu.classList.contains('show') && (active === document.body || menu.contains(active))) {
                toggle.focus();
            }
        });
    }
}, true);
