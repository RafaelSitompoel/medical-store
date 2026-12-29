export const rupiah = (n) => 'Rp' + Math.round(n).toLocaleString('id-ID')
export const tanggal = (iso) => new Date(iso).toLocaleString('id-ID', { dateStyle: 'long', timeStyle: 'short' })
