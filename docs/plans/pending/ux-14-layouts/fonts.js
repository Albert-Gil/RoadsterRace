// The game's own fonts, from public/assets/fonts.
document.head.append(Object.assign(document.createElement('style'), { textContent: [['Barlow', 400, 'normal', 'Barlow-Regular'], ['Barlow', 600, 'normal', 'Barlow-SemiBold'], ['Barlow Condensed', 700, 'italic', 'BarlowCondensed-BoldItalic']]
  .map(([family, weight, style, file]) => `@font-face{font-family:"${family}";font-weight:${weight};font-style:${style};src:url("${window.ASSETS}fonts/${file}.ttf")}`).join('') }));
