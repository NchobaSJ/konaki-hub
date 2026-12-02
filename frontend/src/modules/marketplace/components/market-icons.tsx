const icons: Record<string, string> = {
  search: 'm21 21-4.4-4.4M19 11a8 8 0 1 1-16 0 8 8 0 0 1 16 0Z',
  pin: 'M20 10c0 5-8 10-8 10S4 15 4 10a8 8 0 1 1 16 0Z M14 10a2 2 0 1 1-4 0 2 2 0 0 1 4 0Z',
  arrow: 'M4 12h15m-6-6 6 6-6 6',
  home: 'm3 10 9-7 9 7M5 9v11h14V9m-9 11v-6h4v6',
  computer: 'M4 5h16v11H4zM2 19h20',
  palette: 'M12 3a9 9 0 0 0 0 18h1a2 2 0 0 0 1-4 2 2 0 0 1 1-4h4a2 2 0 0 0 2-2 9 8 0 0 0-9-8ZM7 10h.01M10 7h.01M15 7h.01',
  transport: 'M2 15h20v4H2zM4 15l3-6h10l3 6M6 20v1m12-1v1M7 16.5h.01m10 0h.01',
  sparkle: 'm12 3 2.5 6.5L21 12l-6.5 2.5L12 21l-2.5-6.5L3 12l6.5-2.5L12 3Z',
  camera: 'M3 7h4l2-3h6l2 3h4v13H3zM16 13a4 4 0 1 1-8 0 4 4 0 0 1 8 0Z',
  briefcase: 'M3 8h18v12H3zM8 8V4h8v4M3 13h18m-9 0v3',
  bag: 'M5 8h14l2 12H3zM9 8V6a3 3 0 0 1 6 0v2',
  tool: 'm13 7 4-4 4 4-4 4-3-1-8 10-3-3 10-8z',
  heart: 'M12 20S3 15 3 9a4.5 4.5 0 0 1 9-1 4.5 4.5 0 0 1 9 1c0 6-9 11-9 11Z',
  menu: 'M4 6h16M4 12h16M4 18h16',
  bell: 'M18 8a6 6 0 0 0-12 0v5l-2 4h16l-2-4V8m-8 12a2 2 0 0 0 4 0',
  filter: 'M4 7h16M7 12h10m-7 5h4',
}
export function MarketIcon({ name, className = 'size-5' }: { name: string; className?: string }) {
  return <svg aria-hidden="true" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.65"
    strokeLinecap="round" strokeLinejoin="round" className={className}><path d={icons[name] ?? icons.arrow} /></svg>
}
