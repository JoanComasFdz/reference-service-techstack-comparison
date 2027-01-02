// Draws benchmark-run.svg, the animated diagram in the README, from benchmark-run.tritone.
// Run: cd docs/images/benchmark-run && npm install && npm run render
import fs from 'node:fs'
import { createRequire } from 'node:module'
import tritone, { render } from 'tritone'
import { advise } from 'tritone/advise'

const here = new URL('.', import.meta.url)
const require = createRequire(import.meta.url)

// The RabbitMQ and PostgreSQL badges come from Tritone's kit of technology icons.
const techIcons = require.resolve('tritone/icons/tech')
tritone.registerIcons({ prefix: 'logos', loader: async () => JSON.parse(fs.readFileSync(techIcons, 'utf8')) })

const text = fs.readFileSync(new URL('benchmark-run.tritone', here), 'utf8')
const advice = advise(text)
advice.forEach(line => console.warn(line))

const { svg } = await render(text)
fs.writeFileSync(new URL('benchmark-run.svg', here), svg)
console.log(`Wrote benchmark-run.svg (${svg.length.toLocaleString('en')} characters)`)
