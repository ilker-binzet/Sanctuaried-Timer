import React from 'react';

export const colors = { helltide: '#ff705a', boss: '#e9b75d', legion: '#b29af2' };
export type Icon = keyof typeof colors | 'windows' | 'code' | 'layers' | 'package' | 'keyboard' | 'data' | 'overlay';

export function Glyph({ name }: { name: Icon }) {
  if (name === 'windows') {
    return <path fill="currentColor" d="M2 2h9v9H2zm11 0h9v9h-9zM2 13h9v9H2zm11 0h9v9h-9z"/>;
  }
  const paths = {
    helltide: 'M12 2c1 4 5 6 4 11 1-1 2-3 2-4 4 7 1 12-6 13-6 0-10-6-7-12 0 2 2 3 3 4-2-5 1-8 4-12Z M12 13c-1 2-3 4-2 5 1 2 4 2 4 0 1-1-1-4-2-5Z',
    boss: 'M4 3c-1 4 0 7 3 9l-1 3 2 3v3h8v-3l2-3-1-3c3-2 4-5 3-9-2 3-4 4-6 5a8 8 0 0 0-4 0C8 7 6 6 4 3Z M8 13l2 1m4 0 2-1m-5 5v3m3-3v3',
    legion: 'm4 4 16 16M4 9V4h5m11 0L4 20M15 4h5v5m-8 1 3 4-3 4-3-4Z',
    code: 'm8 6-6 6 6 6m8-12 6 6-6 6m-3-16-3 20',
    layers: 'm12 3 10 5-10 5L2 8Zm-9 10 9 5 9-5m-18 5 9 5 9-5',
    package: 'm12 2 9 5v10l-9 5-9-5V7Zm-9 5 9 5 9-5m-9 5v10m-4-17 9 5',
    keyboard: 'M3 5h18v14H3Zm3 4h1m3 0h1m3 0h1m3 0h1M6 12h1m3 0h1m3 0h1m3 0h1M8 16h8',
    data: 'M3 5c0-4 18-4 18 0s-18 4-18 0Zm0 0v14c0 4 18 4 18 0V5M3 12c0 4 18 4 18 0',
    overlay: 'M2 4h20v16H2Zm9 8h8v5h-8Z',
  };
  return <path d={paths[name]} fill="none" stroke="currentColor" strokeWidth="1.65" strokeLinecap="round" strokeLinejoin="round"/>;
}

function Chronometer() {
  return <g transform="translate(837 153)">
    <g fill="none" stroke="#6d4143">
      <circle r="166" strokeDasharray="1 8" opacity=".65"/>
      <circle r="139" opacity=".5"/>
      <path d="M-178 0h26m304 0h27M0-156v11M0 145v13"/>
    </g>
    <path d="M-9-105v-9h18v9" fill="#6d5454"/>
    <rect x="-21" y="-122" width="42" height="11" rx="3" fill="url(#metal)"/>
    <circle r="106" fill="#181418" stroke="#392b30" strokeWidth="5"/>
    <circle r="99" fill="url(#face)" stroke="url(#metal)" strokeWidth="4"/>
    <path d="M0-99a99 99 0 0 1 94 68" fill="none" stroke="#e34f45" strokeWidth="4"/>
    {Array.from({ length: 60 }, (_, i) => <path key={i} d={i % 5 ? 'M0-90v3' : 'M0-91v10'}
      transform={`rotate(${i * 6})`} stroke={i % 5 ? '#655158' : '#cabbb0'} strokeWidth={i % 5 ? 1 : 2.5}/>)}
    <circle r="71" stroke="#453138" fill="none" strokeDasharray="1 5"/>
    <g transform="translate(-12 42)" color={colors.helltide}><Glyph name="helltide"/></g>
    <path d="m-13 16 7-15 61-43-47 54Z" fill="url(#metal)"/>
    <circle r="7" fill="#c7b3a9" stroke="#2a1a20" strokeWidth="2"/>
  </g>;
}

export function Cover({ tr }: { tr: boolean }) {
  return <svg xmlns="http://www.w3.org/2000/svg" width="1080" height="304" viewBox="0 0 1080 304" role="img">
    <title>{tr ? 'Sanctuaried Timer • Diablo IV etkinlik paneli' : 'Sanctuaried Timer • Diablo IV event overlay'}</title>
    <defs>
      <linearGradient id="ground"><stop stopColor="#17151a"/><stop offset=".61" stopColor="#20181e"/><stop offset="1" stopColor="#382027"/></linearGradient>
      <linearGradient id="metal" x2="1" y2=".8"><stop stopColor="#f6e8d8"/><stop offset=".45" stopColor="#b2a49e"/><stop offset=".78" stopColor="#635358"/><stop offset="1" stopColor="#cfb9b0"/></linearGradient>
      <radialGradient id="face"><stop stopColor="#34282b"/><stop offset="1" stopColor="#211b20"/></radialGradient>
    </defs>
    <rect width="1080" height="304" rx="12" fill="url(#ground)"/>
    <path d="M44 35h30" stroke="#fa6956" strokeWidth="3"/>
    <g fontFamily="Arial, sans-serif" fill="#d7cac3">
      <g transform="translate(44 62) scale(.73)" color="#d7cac3"><Glyph name="windows"/></g>
      <text x="73" y="76" fontSize="14" letterSpacing="2">WINDOWS x64</text>
      <text x="44" y="149" fontFamily="Georgia, serif" fontSize="66" fill="#f8efe6">Sanctuaried Timer</text>
      <text x="47" y="191" fontSize="24">{tr ? 'Diablo IV için oyun içi etkinlik paneli' : 'In-game event overlay for Diablo IV'}</text>
      <path d="M46 219h504" stroke="#48353b"/>
      {(['helltide', 'boss', 'legion'] as const).map((name, i) => <g key={name} transform={`translate(${[45, 197, 382][i]} 243)`}>
        <g color={colors[name]}><Glyph name={name}/></g>
        <text x="34" y="18" fontSize="17">{['Helltide', tr ? 'Dünya Bosu' : 'World Boss', 'Legion'][i]}</text>
      </g>)}
    </g>
    <Chronometer/>
  </svg>;
}

export function Badge({ name, label, width, primary = false }: { name: Icon; label: string; width: number; primary?: boolean }) {
  return <svg xmlns="http://www.w3.org/2000/svg" width={width} height="32" viewBox={`0 0 ${width} 32`}>
    <title>{label}</title>
    <rect x=".5" y=".5" width={width - 1} height="31" rx="5" fill={primary ? '#96382f' : '#221d22'} stroke={primary ? '#b74d41' : '#51434a'}/>
    <g transform="translate(10 8) scale(.67)" color={primary ? '#fff5ed' : '#dda894'}><Glyph name={name}/></g>
    <text x="33" y="21" fontFamily="Arial, sans-serif" fontSize="13" fontWeight="600" fill="#fff2e9">{label}</text>
  </svg>;
}
