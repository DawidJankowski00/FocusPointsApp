/** @type {import('tailwindcss').Config} */
module.exports = {
  content: ['./entrypoints/**/*.{html,tsx}', './components/**/*.tsx'],
  theme: {
    extend: {
      colors: {
        surface: { DEFAULT: '#0f172a', card: '#1e293b', border: '#334155' },
        accent: { DEFAULT: '#6366f1', strong: '#4f46e5' },
        success: '#10b981',
        debt: '#f43f5e',
      },
    },
  },
  plugins: [],
};
