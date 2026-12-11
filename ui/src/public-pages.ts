export type Availability = 'Available' | 'Coming Soon' | 'Exploring';

export interface Topic {
  title: string;
  body: string;
  icon: string;
  tone: 'mint' | 'sky' | 'violet' | 'amber';
  availability?: Availability;
  highlights?: string[];
}

export interface PublicPage {
  label: string;
  heading: string;
  intro: string;
  topics: Topic[];
}

export const publicPages: Record<string, PublicPage> = {
  '/features': {
    label: 'Platform',
    heading: 'One hub for every dimension of your life',
    intro:
      'LifeOS brings specialized life-improvement apps together under one roof. Each app is independently deployed for speed and depth, while LifeOS SSO lets you move between them effortlessly.',
    topics: [
      {
        title: 'Finplanner · Financial Clarity',
        body: 'Live today. Track real available cash, credit card statements, loans & EMIs, recurring bills, goals, and shared splits in one dedicated finance workspace.',
        icon: 'pi-wallet',
        tone: 'mint',
        availability: 'Available',
        highlights: ['Safe-to-spend balance', 'Cards, EMIs & splits', 'Runs at /finance']
      },
      {
        title: 'HealthOS · Training & Recovery',
        body: 'Coming next. A dedicated space for workouts, recovery trends, sleep, and nutrition—built to own its own data and integrate with tools like Intervals.icu.',
        icon: 'pi-heart',
        tone: 'sky',
        availability: 'Coming Soon',
        highlights: ['Training & load tracking', 'Intervals.icu sync', 'Separate health store']
      },
      {
        title: 'Independently Deployed Apps',
        body: 'Finance, health, and future modules never tangle into a fragile monolith. Each app ships on its own cadence and scales on its own terms.',
        icon: 'pi-sitemap',
        tone: 'violet',
        highlights: ['Isolated databases', 'Zero cross-app bloat', 'Independent releases']
      },
      {
        title: 'Seamless SSO Bridge',
        body: 'Authentication is handled quietly in the background. Sign in once at LifeOS and open any connected app without juggling separate passwords.',
        icon: 'pi-sparkles',
        tone: 'amber',
        highlights: ['One account across apps', 'Clean app switching', 'Instant session reuse']
      }
    ]
  },
  '/security': {
    label: 'Trust & SSO',
    heading: 'Quietly reliable under the hood',
    intro:
      'LifeOS isn’t a security product—it’s your personal life platform. SSO and isolation simply keep your financial, health, and personal worlds cleanly separated and safe.',
    topics: [
      {
        title: 'One Identity, Separate Sessions',
        body: 'LifeOS verifies who you are via OpenID Connect and S256 PKCE, then each app manages its own HttpOnly session cookie and permissions.',
        icon: 'pi-key',
        tone: 'mint',
        highlights: ['S256 PKCE handshake', 'No OAuth tokens in JS']
      },
      {
        title: 'Strict App Data Boundaries',
        body: 'Finplanner owns financial records; HealthOS will own health metrics and third-party tokens. Signing into the hub never mixes your data across apps.',
        icon: 'pi-database',
        tone: 'sky',
        highlights: ['Dedicated app databases', 'Explicit cross-app consent']
      },
      {
        title: 'Verified Email & Recovery',
        body: 'Accounts are verified with a 6-digit email OTP, protected by rate limits, and backed by self-service password reset that rotates active security stamps.',
        icon: 'pi-envelope',
        tone: 'violet',
        highlights: ['HMAC-SHA256 OTPs', '5-attempt lockout']
      },
      {
        title: 'Independent Sign-Out',
        body: 'Signing out of Finplanner revokes that app’s session immediately without disrupting the rest of your workspace.',
        icon: 'pi-sign-out',
        tone: 'amber',
        highlights: ['Immediate cookie revocation', 'CSRF origin checks']
      }
    ]
  },
  '/roadmap': {
    label: 'Roadmap',
    heading: 'Building the complete personal OS',
    intro:
      'Finplanner is live and proving the model. HealthOS is next in line, followed by new pillars that turn scattered habits and data into one cohesive life.',
    topics: [
      {
        title: 'Finplanner Integration',
        body: 'Full personal finance suite—accounts, credit cards, EMIs, budgets, splits, and insights—connected to LifeOS via SSO.',
        icon: 'pi-wallet',
        tone: 'mint',
        availability: 'Available'
      },
      {
        title: 'Email Verification & Recovery',
        body: '4-step verified account creation, availability checks, and OTP-backed forgot/reset password flows.',
        icon: 'pi-envelope',
        tone: 'mint',
        availability: 'Available'
      },
      {
        title: 'HealthOS',
        body: 'Dedicated health, training, and recovery app with Intervals.icu integration and its own isolated data store.',
        icon: 'pi-heart',
        tone: 'sky',
        availability: 'Coming Soon'
      },
      {
        title: 'Unified Feedback Hub',
        body: 'Report bugs and vote on ideas across every LifeOS app from one place, scoped to the app you’re using.',
        icon: 'pi-comments',
        tone: 'violet',
        availability: 'Coming Soon'
      },
      {
        title: 'Focus, Habits & Journal',
        body: 'Lightweight daily rituals, focus blocks, and reflection modules designed to connect intention with action.',
        icon: 'pi-compass',
        tone: 'amber',
        availability: 'Exploring'
      },
      {
        title: 'Cross-Life Insights',
        body: 'Opt-in connections across pillars—seeing how sleep, training load, spending habits, and energy move together.',
        icon: 'pi-chart-line',
        tone: 'violet',
        availability: 'Exploring'
      }
    ]
  },
  '/insights': {
    label: 'Vision',
    heading: 'Why a unified life platform matters',
    intro:
      'Your finances, health, and daily habits aren’t separate lives—they’re one system. LifeOS is designed around that reality without forcing everything into one giant monolith.',
    topics: [
      {
        title: 'Modular by Design',
        body: 'Each life domain deserves purpose-built tools. Finplanner can evolve rapidly for money, while HealthOS evolves independently for training and recovery.',
        icon: 'pi-th-large',
        tone: 'mint'
      },
      {
        title: 'One Calm Entry Point',
        body: 'Instead of ten bookmarks and ten logins, LifeOS gives you a single workspace launcher and one identity that follows you everywhere.',
        icon: 'pi-compass',
        tone: 'sky'
      },
      {
        title: 'Endless Possibilities, Zero Lock-In',
        body: 'Because each app owns its own schema and deployment, new life pillars can be added, upgraded, or retired without breaking what already works.',
        icon: 'pi-sparkles',
        tone: 'violet'
      }
    ]
  },
  '/about': {
    label: 'About',
    heading: 'About LifeOS',
    intro:
      'LifeOS is a personal operating system built to bring finance, health, and intentional living into one cohesive, independently deployed ecosystem.',
    topics: [
      {
        title: 'The Mission',
        body: 'Make it effortless to understand and improve every part of your life—starting with financial clarity in Finplanner and expanding into physical health with HealthOS.',
        icon: 'pi-flag',
        tone: 'mint'
      },
      {
        title: 'How It’s Built',
        body: 'An Angular 20 portal and .NET 10 + OpenIddict SSO hub backed by PostgreSQL and Redis, connecting independently deployed domain applications.',
        icon: 'pi-code',
        tone: 'sky'
      }
    ]
  }
};

export const publicNavigation = Object.entries(publicPages).map(([path, page]) => ({ path, label: page.label }));
