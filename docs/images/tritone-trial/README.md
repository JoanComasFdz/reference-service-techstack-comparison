# Tritone trial: what happens in a benchmark run

A trial of [Tritone](https://github.com/Felix140/tritone) (0.11.1), to compare with the current diagram. The README is unchanged.

## Tritone: one self-playing SVG, light and dark

![What happens in a benchmark run: set up, warm up, event test, read API test, write API test, report](benchmark-run.svg)

Source: [benchmark-run.tritone](benchmark-run.tritone), rendered with `render(text)` from the `tritone` npm package, with its `tech` icon pack registered for the RabbitMQ and PostgreSQL badges. The picture has no narration or legend: those are only in Tritone's interactive player.

## The current diagram

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="../architecture-dark.svg">
  <img alt="The current architecture diagram" src="../architecture-light.svg">
</picture>
