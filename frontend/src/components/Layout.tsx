import { NavLink, Outlet } from 'react-router-dom'
import { Icon, type IconName } from './Icon'

const menu: { to: string; label: string; icon: IconName }[] = [
  { to: '/', label: 'Início', icon: 'home' },
  { to: '/acervo', label: 'Acervo', icon: 'book' },
  { to: '/emprestimos', label: 'Empréstimos', icon: 'swap' },
  { to: '/leitores', label: 'Leitores', icon: 'people' },
  { to: '/configuracoes', label: 'Configurações', icon: 'gear' },
]

/** Menu ao lado no computador e embaixo no celular. */
export function Layout() {
  return (
    <div className="app">
      <nav>
        <strong>Biblioteca</strong>
        {menu.map(item => (
          <NavLink key={item.to} to={item.to} end>
            <Icon name={item.icon} />
            {item.label}
          </NavLink>
        ))}
      </nav>
      <main>
        <Outlet />
      </main>
    </div>
  )
}
