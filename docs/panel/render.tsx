import React from 'react';
import { renderToStaticMarkup } from 'react-dom/server';
import { readFileSync, writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { join } from 'node:path';
import { Badge, Cover, Glyph, colors, type Icon } from './artwork';

const root = fileURLToPath(new URL('../../', import.meta.url));
const repository = 'https://github.com/ilker-binzet/Sanctuaried-Timer';
const copy = {
  en: {
    file: 'README.md', download: 'Download for Windows', downloadWidth: 188,
    intro: 'Track Helltide, World Boss and Legion while you play. The overlay shows the current Helltide region when confirmed and the next base-game region alongside its start time.',
    nav: ['Quick start', 'Overlay preview', 'Data and accuracy', 'Develop and contribute'],
    anchors: ['quick-start', 'overlay-preview', 'data-and-accuracy', 'develop-and-contribute'],
  },
  tr: {
    file: 'README.tr.md', download: 'Windows için indir', downloadWidth: 162,
    intro: 'Diablo IV oynarken Helltide, Dünya Bosu ve Legion sayaçlarını takip edin. Panel, doğrulandığında mevcut Helltide bölgesini ve sıradaki ana oyun bölgesini başlangıç saatiyle birlikte gösterir.',
    nav: ['Hızlı başlangıç', 'Panel önizlemesi', 'Veri ve doğruluk', 'Geliştirme ve katkı'],
    anchors: ['hızlı-başlangıç', 'panel-önizlemesi', 'veri-ve-doğruluk', 'geliştirme-ve-katkı'],
  },
};
type Language = keyof typeof copy;
const navIcons: Icon[] = ['keyboard', 'overlay', 'data', 'code'];

function Header({ lang }: { lang: Language }) {
  const c = copy[lang];
  return <>
    <p align="right">{lang === 'en' ? <strong>English</strong> : <a href="README.md" lang="en">English</a>}
      {'　/　'}{lang === 'tr' ? <strong>Türkçe</strong> : <a href="README.tr.md" lang="tr">Türkçe</a>}</p>
    <h1><img src={`docs/readme/cover-${lang}.svg`} width="1080" alt={lang === 'en' ? 'Sanctuaried Timer — Diablo IV event overlay for Windows' : 'Sanctuaried Timer — Windows için Diablo IV etkinlik paneli'}/></h1>
    <p>{c.intro}</p>
    <p><a href={`${repository}/releases/latest`}><img src={`docs/readme/download-${lang}.svg`} height="32" alt={c.download}/></a></p>
    <p>{c.nav.map((label, i) => <React.Fragment key={label}>{i > 0 && '　·　'}
      <a href={`#${c.anchors[i]}`}><img src={`docs/readme/nav-${navIcons[i]}.svg`} width="16" height="16" alt=""/>{' '}{label}</a></React.Fragment>)}</p>
  </>;
}

const stack: [string, Icon, string, number, string][] = [
  ['csharp', 'code', 'C#', 64, `${repository}/tree/main/Core`],
  ['dotnet', 'package', '.NET 10', 93, `${repository}/blob/main/Windows/SanctuaryTimers.csproj`],
  ['wpf', 'layers', 'WPF', 76, `${repository}/blob/main/Windows/OverlayWindow.xaml`],
];
function DeveloperBadges() {
  return <p>{stack.map(([id, , label, , href]) => <React.Fragment key={id}>
    <a href={href}><img src={`docs/readme/stack-${id}.svg`} height="32" alt={label}/></a>{' '}
  </React.Fragment>)}</p>;
}

function asset(name: string, artwork: React.ReactElement) {
  writeFileSync(join(root, 'docs/readme', name + '.svg'), renderToStaticMarkup(artwork) + '\n');
}
function updateSection(text: string, section: string, panel: React.ReactElement) {
  const begin = `<!-- panel:${section} -->`, end = `<!-- /panel:${section} -->`;
  if (!text.includes(begin) || !text.includes(end)) throw new Error(`Missing markers for ${section}`);
  const html = renderToStaticMarkup(panel).replace(/<link\b[^>]*>/g, '').replace(/(<\/(?:p|h1)>)(?=<)/g, '$1\n\n');
  return text.replace(new RegExp(begin + '[\\s\\S]*?' + end), () => `${begin}\n\n${html}\n\n${end}`);
}

for (const icon of navIcons) {
  asset('nav-' + icon, <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" color="#a97566"><Glyph name={icon}/></svg>);
}
for (const name of Object.keys(colors) as (keyof typeof colors)[]) {
  asset('event-' + name, <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 32 32">
    <rect width="32" height="32" rx="6" fill="#221d22"/>
    <g transform="translate(4 4)" color={colors[name]}><Glyph name={name}/></g>
  </svg>);
}
for (const [id, name, label, width] of stack) asset('stack-' + id, <Badge {...{ name, label, width }}/>);
for (const lang of ['en', 'tr'] as const) {
  const c = copy[lang];
  asset('cover-' + lang, <Cover tr={lang === 'tr'}/>);
  asset('download-' + lang, <Badge name="windows" label={c.download} width={c.downloadWidth} primary/>);
  const path = join(root, c.file);
  let text = updateSection(readFileSync(path, 'utf8'), 'header', <Header lang={lang}/>);
  writeFileSync(path, updateSection(text, 'stack', <DeveloperBadges/>));
}
