// DEVELOPMENT ONLY. The static tokens configured in the API's
// appsettings.Development.json, offered in a "Sign in as" picker so the panel
// can see the role rules working. In production the user signs in through the
// Ministry's identity provider (OIDC) and the token comes from that sign-in.

export interface DevUser {
  token: string
  label: string
  canRecordContacts: boolean // only clinicians write; district officers only read
}

export const DEV_USERS: DevUser[] = [
  { token: 'dev-clinician-0101', label: 'Clinician, Mwansa Urban Clinic (FAC-0101)', canRecordContacts: true },
  { token: 'dev-clinician-0207', label: 'Clinician, Kalemba Rural Health Centre (FAC-0207)', canRecordContacts: true },
  { token: 'dev-district-officer', label: 'District officer (all facilities)', canRecordContacts: false },
]
