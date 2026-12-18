<script setup lang="ts">
/**
 * AppChart — chart.js on a canvas, replacing PrimeVue's `Chart` (which was the
 * same thing with PrimeVue's wrapper). Same props: type, data, options. The
 * chart re-renders when data or options change and is destroyed on unmount.
 */
import { Chart, registerables, type ChartData, type ChartOptions, type ChartType } from 'chart.js'

Chart.register(...registerables)

const props = defineProps<{
  type: ChartType
  data: ChartData
  options?: ChartOptions
}>()

const canvas = ref<HTMLCanvasElement | null>(null)
let chart: Chart | null = null

function render() {
  chart?.destroy()
  if (!canvas.value) return
  chart = new Chart(canvas.value, {
    type: props.type,
    // A plain copy: chart.js writes into the data it is given, and doing that
    // to a Vue reactive object re-triggers the watcher below.
    data: structuredClone(toRaw(props.data)),
    options: { responsive: true, maintainAspectRatio: false, ...props.options },
  })
}

onMounted(render)
watch(() => [props.data, props.options], render, { deep: true })
onBeforeUnmount(() => chart?.destroy())
</script>

<template>
  <div class="relative">
    <canvas ref="canvas" />
  </div>
</template>
