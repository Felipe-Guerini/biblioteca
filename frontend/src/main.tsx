import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
// Fontes vão dentro do programa: funciona sem internet.
import '@fontsource/atkinson-hyperlegible/400.css'
import '@fontsource/atkinson-hyperlegible/700.css'
import '@fontsource/bitter/600.css'
import '@fontsource/bitter/700.css'
import './styles.css'
import App from './App'
import { ErrorBoundary } from './components/ErrorBoundary'

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <ErrorBoundary>
      <App />
    </ErrorBoundary>
  </StrictMode>,
)
