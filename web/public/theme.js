// Sets the saved colors before anything is painted. It is a file of its own because the Connector does not allow scripts inside the page. See src/theme.ts.
document.documentElement.dataset.theme = localStorage.getItem('codevisual.theme') === 'light' ? 'light' : 'dark'
