import { Component, type ReactNode } from 'react'

/** Se alguma tela quebrar, mostra o que fazer em vez de uma página em branco. */
export class ErrorBoundary extends Component<{ children: ReactNode }, { broken: boolean }> {
  state = { broken: false }

  static getDerivedStateFromError() {
    return { broken: true }
  }

  render() {
    if (!this.state.broken) return this.props.children
    return (
      <div className="auth">
        <div>
          <p className="bad" role="alert">Algo deu errado nesta tela.</p>
          <button type="button" className="btn solid" onClick={() => location.assign('/')}>Atualizar a tela</button>
        </div>
      </div>
    )
  }
}
