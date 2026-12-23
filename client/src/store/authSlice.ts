import { createSlice, type PayloadAction } from '@reduxjs/toolkit'

// Same shape as the answer of GET /api/auth/me.
export interface AccountInfo {
  email: string
  householdId: number
  householdName: string
}

// 'unknown' = we have not asked the server yet (for example right after the page loads).
// It is separate from 'signedOut', so a screen can wait instead of flashing the login page.
export interface AuthState {
  status: 'unknown' | 'signedOut' | 'signedIn'
  account: AccountInfo | null
}

const initialState: AuthState = { status: 'unknown', account: null }

const authSlice = createSlice({
  name: 'auth',
  initialState,
  reducers: {
    signedIn(state, action: PayloadAction<AccountInfo>) {
      state.status = 'signedIn'
      state.account = action.payload
    },
    signedOut(state) {
      state.status = 'signedOut'
      state.account = null
    },
  },
})

export const { signedIn, signedOut } = authSlice.actions
export default authSlice.reducer
