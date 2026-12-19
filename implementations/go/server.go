package main

import (
	"encoding/json"
	"fmt"
	"log"
	"net/http"

	"github.com/gorilla/mux"
)

// Server handles HTTP requests
type Server struct {
	db     *Database
	router *mux.Router
	config *Config
}

// NewServer creates a new HTTP server
func NewServer(config *Config, db *Database) *Server {
	server := &Server{
		db:     db,
		router: mux.NewRouter(),
		config: config,
	}

	server.setupRoutes()
	return server
}

// setupRoutes configures the HTTP routes
func (s *Server) setupRoutes() {
	s.router.HandleFunc("/kpi", s.handleGetKpi).Methods("GET")
	s.router.HandleFunc("/instrument-status", s.handlePostInstrumentStatus).Methods("POST")
}

// handleGetKpi handles GET /kpi requests
func (s *Server) handleGetKpi(w http.ResponseWriter, r *http.Request) {
	status, err := s.db.GetLatestInstrumentStatus()
	if err != nil {
		log.Printf("Error fetching latest status: %v", err)
		http.Error(w, "Internal server error", http.StatusInternalServerError)
		return
	}

	if status == nil {
		w.WriteHeader(http.StatusNotFound)
		return
	}

	w.Header().Set("Content-Type", "application/json")
	if err := json.NewEncoder(w).Encode(status); err != nil {
		log.Printf("Error encoding status response: %v", err)
		http.Error(w, "Failed to encode response", http.StatusInternalServerError)
		return
	}
}

// Start starts the HTTP server
func (s *Server) Start() error {
	addr := fmt.Sprintf(":%d", s.config.ServerPort)
	log.Printf("HTTP server listening on %s", addr)
	return http.ListenAndServe(addr, s.router)
}

// handlePostInstrumentStatus handles POST /instrument-status: stores one instrument.status.changed event and answers
// its id
func (s *Server) handlePostInstrumentStatus(w http.ResponseWriter, r *http.Request) {
	var event InstrumentStatusChangedEvent
	if err := json.NewDecoder(r.Body).Decode(&event); err != nil {
		http.Error(w, "Invalid JSON", http.StatusBadRequest)
		return
	}

	deviceID := event.GetDeviceID()
	previousStatus := event.GetPreviousStatus()
	currentStatus := event.GetCurrentStatus()
	if deviceID == "" || previousStatus == "" || currentStatus == "" {
		http.Error(w, "deviceId, previousStatus and currentStatus are required", http.StatusBadRequest)
		return
	}

	status, err := s.db.SaveInstrumentStatus(deviceID, previousStatus, currentStatus)
	if err != nil {
		log.Printf("Error saving instrument status: %v", err)
		http.Error(w, "Internal server error", http.StatusInternalServerError)
		return
	}

	w.Header().Set("Content-Type", "application/json")
	w.WriteHeader(http.StatusCreated)
	if err := json.NewEncoder(w).Encode(map[string]int32{"id": status.ID}); err != nil {
		log.Printf("Error encoding created response: %v", err)
	}
}
