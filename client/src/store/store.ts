import { configureStore } from '@reduxjs/toolkit'
import authReducer from './authSlice'

export const store = configureStore({
  reducer: {
    auth: authReducer,
  },
})

// Types derived from the store itself, so they never go out of date.
export type RootState = ReturnType<typeof store.getState>
export type AppDispatch = typeof store.dispatch
