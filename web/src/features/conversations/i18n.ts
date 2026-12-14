import { registerMessages } from '@/i18n'

registerMessages('conversations', {
  es: {
    title: 'Historial de conversaciones',
    new: 'Nueva conversación',
    search: 'Buscar conversación…',
    searchLabel: 'Buscar en el historial',
    groups: {
      today: 'Hoy',
      week: 'Esta semana',
      older: 'Anteriores',
    },
    empty: 'Todavía no hay conversaciones. Hacé tu primera pregunta.',
    noMatch: 'Ninguna conversación coincide con «{query}».',
    loadError: 'No se pudo cargar el historial.',
    delete: 'Borrar «{title}»',
    confirmDelete: '¿Borrar esta conversación?',
    confirm: 'Borrar',
    cancel: 'Cancelar',
    deleteError: 'No se pudo borrar la conversación.',
    showing: 'Se muestran las {shown} más recientes de {total}.',
  },
  en: {
    title: 'Conversation history',
    new: 'New conversation',
    search: 'Find a conversation…',
    searchLabel: 'Search the history',
    groups: {
      today: 'Today',
      week: 'This week',
      older: 'Older',
    },
    empty: 'No conversations yet. Ask your first question.',
    noMatch: 'No conversation matches “{query}”.',
    loadError: 'The history could not be loaded.',
    delete: 'Delete “{title}”',
    confirmDelete: 'Delete this conversation?',
    confirm: 'Delete',
    cancel: 'Cancel',
    deleteError: 'The conversation could not be deleted.',
    showing: 'Showing the {shown} most recent of {total}.',
  },
})
