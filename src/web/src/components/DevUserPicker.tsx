import type { DevUser } from '../auth/devUsers'

interface Props {
  users: DevUser[]
  token: string
  onTokenChange: (token: string) => void
}

// DEVELOPMENT ONLY: the "Signed in as" picker, shown in the top bar inside a
// dashed box so nobody mistakes it for part of the real screen. In production
// this place shows the signed-in user instead (see auth/devUsers.ts).
export function DevUserPicker({ users, token, onTokenChange }: Props) {
  return (
    <div className="dev-picker">
      <label htmlFor="signed-in-as">Signed in as (development only)</label>
      <select id="signed-in-as" value={token} onChange={(e) => onTokenChange(e.target.value)}>
        {users.map((u) => (
          <option key={u.token} value={u.token}>
            {u.label}
          </option>
        ))}
      </select>
    </div>
  )
}
