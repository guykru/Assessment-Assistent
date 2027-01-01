'use strict';

// Nur auf der Seite nach dem Anmelden, siehe ZugangApi.cs. Den Speicher trennt der Browser nach Port, ein Cookie nicht.
localStorage.setItem('seite', document.documentElement.dataset.seite);
location.replace('/');
