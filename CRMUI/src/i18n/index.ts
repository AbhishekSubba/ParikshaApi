import i18n from 'i18next';
import { initReactI18next } from 'react-i18next';
import { STORAGE_KEYS } from '@/config/constants';
import { readString } from '@/lib/storage';
import en from './locales/en.json';
import hi from './locales/hi.json';

export type Language = 'en' | 'hi';

export const languages: { code: Language; label: string }[] = [
  { code: 'en', label: 'English' },
  { code: 'hi', label: 'हिन्दी' },
];

function initialLanguage(): Language {
  const saved = readString(STORAGE_KEYS.language);
  return saved === 'hi' ? 'hi' : 'en';
}

void i18n.use(initReactI18next).init({
  resources: {
    en: { translation: en },
    hi: { translation: hi },
  },
  lng: initialLanguage(),
  fallbackLng: 'en',
  interpolation: { escapeValue: false },
});

document.documentElement.lang = i18n.language;

export default i18n;
