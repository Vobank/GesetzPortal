# Security

## Reporting a problem

Please do **not** describe a security problem in a public issue.

- Use **"Report a vulnerability"** on the [Security tab](https://github.com/Vobank/GesetzPortal/security) of this
  repository. The report stays private between you and the maintainer.
- If that button is not there, open an issue titled "Security contact" with no details, and you will get a private way
  to send them.

The maintainer tries to answer within a week. Please give time for a fix before you publish anything.

## Scope

The `main` branch is the only supported version. The project is being rebuilt, so a problem may already be gone in the
new version; reports are still welcome.

Of special interest: anything that lets one user read or change another user's data, bypasses the e-mail confirmation,
sign-in limits, passkeys or two-factor sign-in, gets HTML or script into a page through law texts or search, or makes the
consultation show a provision that does not exist.

Accounts, packages and the consultation are switched off on the public server, so please test them on your own copy
(see the README), not on the live site.
