# Local test credentials

**Development only. Never deploy these credentials or reuse this password.** The shared password is `Test@12345!`; it is configured as `Seeding:TestPassword` in `src/CakeShop.Api/appsettings.Development.json`.

| Service | URL |
| --- | --- |
| Master console and customer hub | <http://localhost:3000> |
| XYZ storefront and staff console | <http://xyz.localhost:3000> |
| ABC storefront and staff console | <http://abc.localhost:3000> |
| API Swagger | <http://localhost:5080/swagger> |
| API health | <http://localhost:5080/health> |
| Mailpit inbox | <http://localhost:8025> |

Sign in to staff at `/admin/login`, customers at `/login`, and the Super Admin at the master host `/`. Tenant accounts must use their matching host. The `shared.customer@example.test` account has a membership in both tenants; its orders and store credit remain tenant-specific.

Credential table format is consumed by `scripts/verify-credentials`; keep each account as one row and do not put real credentials here.

| Host | Type | Role | Email | Password | Landing | Notes |
| --- | --- | --- | --- | --- | --- | --- |
| `localhost` | staff | Super Admin | `superadmin@master.test` | `Test@12345!` | `/platform` | Platform user; tenant staff accounts are refused on master host. |
| `localhost` | staff | Platform Support | `support@master.test` | `Test@12345!` | `/platform` | Read-mostly platform user; can view audit logs and start time-boxed tenant-admin impersonation, but cannot manage platform users. |
| `xyz.localhost` | staff | Business Owner | `owner@xyz.test` | `Test@12345!` | `/admin` | Assigned to all tenant branches. |
| `xyz.localhost` | staff | Finance Manager | `finance@xyz.test` | `Test@12345!` | `/admin` | Assigned to all tenant branches. |
| `xyz.localhost` | staff | Branch Manager 1 (branch 1) | `branchmanager1@xyz.test` | `Test@12345!` | `/admin` | Branch 1 only. |
| `xyz.localhost` | staff | Branch Manager 2 (branch 2) | `branchmanager2@xyz.test` | `Test@12345!` | `/admin` | Branch 2 only. |
| `xyz.localhost` | staff | Customer Service | `cs@xyz.test` | `Test@12345!` | `/admin` |  |
| `xyz.localhost` | staff | Production Manager | `prodmanager@xyz.test` | `Test@12345!` | `/admin` |  |
| `xyz.localhost` | staff | Baker | `baker@xyz.test` | `Test@12345!` | `/admin` |  |
| `xyz.localhost` | staff | Decorator | `decorator@xyz.test` | `Test@12345!` | `/admin` |  |
| `xyz.localhost` | staff | Collection Officer | `collection@xyz.test` | `Test@12345!` | `/admin` |  |
| `xyz.localhost` | staff | Logistics Officer | `logistics@xyz.test` | `Test@12345!` | `/admin` |  |
| `xyz.localhost` | staff | Rider 1 | `rider1@xyz.test` | `Test@12345!` | `/admin` |  |
| `xyz.localhost` | staff | Rider 2 | `rider2@xyz.test` | `Test@12345!` | `/admin` |  |
| `xyz.localhost` | staff | Store Keeper | `storekeeper@xyz.test` | `Test@12345!` | `/admin` | Phase 5 inventory walkthroughs: ingredients, stock, recipes, purchasing, transfers, counts, wastage and reports. |
| `xyz.localhost` | staff | Marketing | `marketing@xyz.test` | `Test@12345!` | `/admin` | Phase 5 promotions, CMS, featured content, SEO, review moderation and notification walkthroughs. |
| `xyz.localhost` | customer | Customer 1 | `customer1@xyz.test` | `Test@12345!` | `/account` |  |
| `xyz.localhost` | customer | Customer 2 (has store credit) | `customer2@xyz.test` | `Test@12345!` | `/account` | Customer account with store credit. |
| `xyz.localhost` | customer | Shared customer | `shared.customer@example.test` | `Test@12345!` | `/account` | One account; separate membership and orders per tenant. |
| `abc.localhost` | staff | Business Owner | `owner@abc.test` | `Test@12345!` | `/admin` | Assigned to all tenant branches. |
| `abc.localhost` | staff | Finance Manager | `finance@abc.test` | `Test@12345!` | `/admin` | Assigned to all tenant branches. |
| `abc.localhost` | staff | Branch Manager 1 (branch 1) | `branchmanager1@abc.test` | `Test@12345!` | `/admin` | Branch 1 only. |
| `abc.localhost` | staff | Branch Manager 2 (branch 2) | `branchmanager2@abc.test` | `Test@12345!` | `/admin` | Branch 2 only. |
| `abc.localhost` | staff | Customer Service | `cs@abc.test` | `Test@12345!` | `/admin` |  |
| `abc.localhost` | staff | Production Manager | `prodmanager@abc.test` | `Test@12345!` | `/admin` |  |
| `abc.localhost` | staff | Baker | `baker@abc.test` | `Test@12345!` | `/admin` |  |
| `abc.localhost` | staff | Decorator | `decorator@abc.test` | `Test@12345!` | `/admin` |  |
| `abc.localhost` | staff | Collection Officer | `collection@abc.test` | `Test@12345!` | `/admin` |  |
| `abc.localhost` | staff | Logistics Officer | `logistics@abc.test` | `Test@12345!` | `/admin` |  |
| `abc.localhost` | staff | Rider 1 | `rider1@abc.test` | `Test@12345!` | `/admin` |  |
| `abc.localhost` | staff | Rider 2 | `rider2@abc.test` | `Test@12345!` | `/admin` |  |
| `abc.localhost` | staff | Store Keeper | `storekeeper@abc.test` | `Test@12345!` | `/admin` | Phase 5 inventory walkthroughs: ingredients, stock, recipes, purchasing, transfers, counts, wastage and reports. |
| `abc.localhost` | staff | Marketing | `marketing@abc.test` | `Test@12345!` | `/admin` | Phase 5 promotions, CMS, featured content, SEO, review moderation and notification walkthroughs. |
| `abc.localhost` | customer | Customer 1 | `customer1@abc.test` | `Test@12345!` | `/account` |  |
| `abc.localhost` | customer | Customer 2 (has store credit) | `customer2@abc.test` | `Test@12345!` | `/account` | Customer account with store credit. |
| `abc.localhost` | customer | Shared customer | `shared.customer@example.test` | `Test@12345!` | `/account` | One account; separate membership and orders per tenant. |

The development seed also retains older `demo.*` compatibility identities for existing journeys; the verifier covers the credential rows above. Set `API_BASE_URL` and `Tenancy__InternalApiKey` when using a non-default local API configuration.

Phase 6.3 does not add new login identities. The Super Admin credentials above can manage seeded plans, feature flags, tenant assignments, and tenant overrides from the platform host.

Run `powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/verify-credentials.ps1` (or `scripts/verify-credentials` from Bash) to test every table row against the API.
