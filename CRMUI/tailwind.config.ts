import type { Config } from 'tailwindcss';

/** Colours come from CSS variables (see src/styles/globals.css) so light and dark mode share one palette. */
const channel = (name: string): string => `rgb(var(--${name}) / <alpha-value>)`;

export default {
  darkMode: 'class',
  content: ['./index.html', './src/**/*.{ts,tsx}'],
  theme: {
    extend: {
      colors: {
        background: channel('background'),
        foreground: channel('foreground'),
        card: channel('card'),
        muted: channel('muted'),
        'muted-foreground': channel('muted-foreground'),
        border: channel('border'),
        input: channel('input'),
        ring: channel('ring'),
        primary: {
          DEFAULT: channel('primary'),
          foreground: channel('primary-foreground'),
          text: channel('primary-text'),
          soft: channel('primary-soft'),
        },
        success: {
          DEFAULT: channel('success'),
          text: channel('success-text'),
          soft: channel('success-soft'),
        },
        warning: {
          DEFAULT: channel('warning'),
          text: channel('warning-text'),
          soft: channel('warning-soft'),
        },
        destructive: {
          DEFAULT: channel('destructive'),
          text: channel('destructive-text'),
          soft: channel('destructive-soft'),
        },
        marked: {
          DEFAULT: channel('marked'),
          text: channel('marked-text'),
        },
      },
      fontFamily: {
        sans: ['"Inter Variable"', 'Inter', 'system-ui', '-apple-system', 'Segoe UI', 'sans-serif'],
      },
      keyframes: {
        'fade-in': { from: { opacity: '0' }, to: { opacity: '1' } },
        'fade-out': { from: { opacity: '1' }, to: { opacity: '0' } },
        'slide-in-left': { from: { transform: 'translateX(-100%)' }, to: { transform: 'translateX(0)' } },
        'slide-out-left': { from: { transform: 'translateX(0)' }, to: { transform: 'translateX(-100%)' } },
        'slide-in-bottom': { from: { transform: 'translateY(100%)' }, to: { transform: 'translateY(0)' } },
        'slide-out-bottom': { from: { transform: 'translateY(0)' }, to: { transform: 'translateY(100%)' } },
        'zoom-in': { from: { opacity: '0', transform: 'translate(-50%, -48%) scale(0.97)' }, to: { opacity: '1', transform: 'translate(-50%, -50%) scale(1)' } },
      },
      animation: {
        'fade-in': 'fade-in 150ms ease-out',
        'fade-out': 'fade-out 120ms ease-in',
        'slide-in-left': 'slide-in-left 200ms ease-out',
        'slide-out-left': 'slide-out-left 160ms ease-in',
        'slide-in-bottom': 'slide-in-bottom 220ms ease-out',
        'slide-out-bottom': 'slide-out-bottom 180ms ease-in',
        'zoom-in': 'zoom-in 160ms ease-out',
      },
    },
  },
} satisfies Config;
