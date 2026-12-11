export const previewViews = [
  {
    id: 'apps',
    label: 'Life Pillars',
    icon: 'pi-th-large',
    title: 'Your unified hub',
    description: 'Independently deployed apps connected by one LifeOS sign-in.',
    rows: [
      { title: 'Finplanner', detail: 'Cashflow, cards, EMIs & splits', status: 'Live', icon: 'pi-wallet', available: true },
      { title: 'HealthOS', detail: 'Training, recovery & Intervals.icu', status: 'Coming Soon', icon: 'pi-heart', available: false },
      { title: 'Habits & Focus', detail: 'Daily rituals & reflection', status: 'Exploring', icon: 'pi-compass', available: false }
    ]
  },
  {
    id: 'architecture',
    label: 'Architecture',
    icon: 'pi-sitemap',
    title: 'Separately deployed',
    description: 'Each domain owns its data, database, and release cycle.',
    rows: [
      { title: 'Finplanner App', detail: 'Independent API & UI at /finance', status: 'Isolated', icon: 'pi-server', available: true },
      { title: 'LifeOS SSO Hub', detail: 'Connects apps without sharing data', status: 'Active', icon: 'pi-sparkles', available: true }
    ]
  },
  {
    id: 'possibility',
    label: 'Possibilities',
    icon: 'pi-bolt',
    title: 'Built to grow with you',
    description: 'Add new life modules without rebuilding what works.',
    rows: [
      { title: 'Cross-life insights', detail: 'Opt-in links between health & finance', status: 'Exploring', icon: 'pi-chart-line', available: false },
      { title: 'Unified Feedback', detail: 'One place for ideas across all apps', status: 'Coming Soon', icon: 'pi-comments', available: false }
    ]
  }
] as const;

export type PreviewView = (typeof previewViews)[number];

export const homeFeatures = [
  { icon: 'pi-wallet', tone: 'mint', title: 'Finplanner (Live)', text: 'Master your cashflow, cards, EMIs, and shared expenses today.', href: '/features' },
  { icon: 'pi-heart', tone: 'sky', title: 'HealthOS (Coming)', text: 'Track training load, recovery, and wellness in a dedicated app.', href: '/roadmap' },
  { icon: 'pi-sparkles', tone: 'violet', title: 'Endless Possibilities', text: 'One calm hub connecting independently deployed life tools.', href: '/insights' }
] as const;
