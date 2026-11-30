<template>
  <div>
    <router-link to="/consultas" style="font-size:14px; color:#1a73e8">← Volver a consultas</router-link>
    <div v-if="consulta" class="card" style="margin-top: 20px; max-width: 560px">
      <h2>Consulta #{{ consulta.id }}</h2>
      <div class="detail-row"><span class="label">Afiliado</span><span>{{ consulta.afiliado?.nombreCompleto }}</span></div>
      <div class="detail-row"><span class="label">DNI</span><span>{{ consulta.afiliado?.dni }}</span></div>
      <div class="detail-row"><span class="label">Profesional</span><span>{{ consulta.profesional?.nombreCompleto }}</span></div>
      <div class="detail-row"><span class="label">Especialidad</span><span>{{ consulta.profesional?.especialidad }}</span></div>
      <div class="detail-row"><span class="label">Fecha y hora</span><span>{{ formatFecha(consulta.fechaHora) }}</span></div>
      <div class="detail-row"><span class="label">Modalidad</span><span>{{ consulta.modalidad }}</span></div>
      <div class="detail-row"><span class="label">Estado</span><span>{{ consulta.estado }}</span></div>
      <div class="detail-row"><span class="label">Motivo</span><span>{{ consulta.motivo }}</span></div>

      <div style="display: flex; gap: 10px">
        <button v-if="consulta.estado === 'Pendiente'" @click="confirmar">Confirmar consulta</button>
        <button v-if="puedeGestionar && !esFutura" @click="registrarAtencion">Registrar atención</button>
        <button v-if="puedeCancelar" class="btn-danger" @click="cancelar">Cancelar consulta</button>
        <button v-if="puedeGestionar && !esFutura" @click="marcarInasistencia">Marcar inasistencia</button>
      </div>
    </div>
    <p v-else>Cargando...</p>
  </div>
</template>

<script>
import { consultasApi } from '../services/api'

export default {
  name: 'ConsultaDetalle',
  data() {
    return {
      consulta: null
    }
  },
  computed: {
    puedeGestionar() {
      return this.consulta !== null && ['Pendiente', 'Confirmado'].includes(this.consulta.estado)
    },
    puedeCancelar() {
      const limiteCancelacion = new Date(Date.now() + 24 * 60 * 60 * 1000)
      return this.puedeGestionar && new Date(this.consulta.fechaHora) > limiteCancelacion
    },
    esFutura() {
      return this.consulta !== null && new Date(this.consulta.fechaHora) > new Date()
    }
  },
  mounted() {
    this.cargarConsulta()
  },
  methods: {
    formatFecha(fecha) {
      return new Date(fecha).toLocaleString('es-AR')
    },
    mostrarError(error) {
      alert(error.response?.data?.mensaje || 'Error al procesar la solicitud')
    },
    async cargarConsulta() {
      try {
        const res = await consultasApi.getById(this.$route.params.id)
        this.consulta = res.data
      } catch (error) {
        this.mostrarError(error)
      }
    },
    async confirmar() {
      try {
        await consultasApi.actualizarEstado(this.consulta.id, { estado: 'Confirmado' })
        await this.cargarConsulta()
      } catch (error) {
        this.mostrarError(error)
      }
    },
    async registrarAtencion() {
      try {
        await consultasApi.registrarAtencion(this.consulta.id)
        await this.cargarConsulta()
      } catch (error) {
        this.mostrarError(error)
      }
    },
    async cancelar() {
      try {
        await consultasApi.cancelar(this.consulta.id)
        await this.cargarConsulta()
      } catch (error) {
        this.mostrarError(error)
      }
    },
    async marcarInasistencia() {
      try {
        await consultasApi.marcarInasistencia(this.consulta.id)
        await this.cargarConsulta()
      } catch (error) {
        this.mostrarError(error)
      }
    }
  }
}
</script>

<style scoped>
.detail-row {
  display: flex;
  padding: 10px 0;
  border-bottom: 1px solid #f0f0f0;
  font-size: 14px;
}
.label {
  width: 130px;
  font-weight: 600;
  color: #666;
  flex-shrink: 0;
}
</style>
